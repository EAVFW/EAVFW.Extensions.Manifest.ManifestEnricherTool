using System.Text.Json;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using EAVFW.Extensions.Manifest.SDK;
using Newtonsoft.Json.Linq;

namespace EAVFW.Cli.Commands;

public enum EarlierSource
{
    /// <summary>What the local database was given.</summary>
    LocalDatabase,
    /// <summary>The newest version in <c>manifests</c>, as nobody knows what the local database has.</summary>
    KeptVersion,
}

/// <summary>The complete manifest that the tables are compared with.</summary>
public sealed record EarlierModel(EarlierSource Source, LintManifest Manifest);

/// <summary>What is wrong in a model, and what it does to the tables. Making it changes nothing in the app.</summary>
public sealed class ModelCheck : IDisposable
{
    public const string CannotGenerate = "cannot-generate";
    public const string VersionInUse = "version-in-use";
    public const string ToolVersionsDiffer = "tool-versions-differ";

    private ModelCheck()
    {
    }

    /// <summary>The complete manifest, or null when it could not be made.</summary>
    public CompleteManifest? Complete { get; private init; }

    /// <summary>Null when there is no earlier version, so that everything is new.</summary>
    public EarlierModel? Earlier { get; private init; }

    public required IReadOnlyList<ReportFinding> Findings { get; init; }

    /// <summary>Empty when the complete manifest could not be made.</summary>
    public IReadOnlyList<ReportChange> Changes { get; private init; } = [];

    /// <summary>What was found by rules that are turned off in <c>eavfw-lint.json</c>.</summary>
    public int TurnedOff { get; private init; }

    public int Errors => Findings.Count(finding => finding.Severity == "error");

    public int Warnings => Findings.Count - Errors;

    public bool ChangesDatabase => Changes.Any(TableChanges.ChangesDatabase);

    /// <param name="subjects">Which rules to run. All of them when it is left out.</param>
    public static async Task<ModelCheck> RunAsync(AppModel model, string since, CancellationToken cancellation, params LintSubject[] subjects)
    {
        var lint = Linter.Run(Path.GetDirectoryName(model.Manifest)!, Path.GetFileName(model.Manifest), since, subjects);
        var findings = lint.Findings.Select(finding => Describe(model, finding)).ToList();

        CompleteManifest? complete = null;
        try
        {
            complete = await CompleteManifest.MakeAsync(model.Manifest, model.Folder, await model.GetPrefixAsync(cancellation));
        }
        catch (Exception exception) when (IsAboutManifest(exception))
        {
            // The linter tells the same with a line.
            if (lint.Errors == 0)
                findings.Add(CannotMake(model, exception));
        }

        try
        {
            var earlier = FindEarlier(model);
            IReadOnlyList<ReportChange> changes = [];
            if (complete != null)
            {
                findings.AddRange(CheckComplete(model, complete, findings));
                changes = TableChanges.Compare(earlier?.Manifest, complete.Manifest, FindBefore(model, earlier));

                if (earlier?.Source == EarlierSource.LocalDatabase && earlier.Manifest.Version == complete.Manifest.Version &&
                    changes.Any(TableChanges.ChangesDatabase) && findings.All(finding => finding.Code != GenerateCommand.VersionNotRaisedCode))
                {
                    findings.Add(new ReportFinding(VersionInUse, "error", model.Name(model.Manifest), null, null, "version",
                        $"The local database already has version {earlier.Manifest.Version}, so it will not get this change.", "Run \"dotnet eavfw new-version\"."));
                }
            }

            findings.AddRange(CheckTools(model));
            return new ModelCheck { Complete = complete, Earlier = earlier, Findings = findings, Changes = changes, TurnedOff = lint.TurnedOff };
        }
        catch
        {
            complete?.Dispose();
            throw;
        }
    }

    /// <summary>The generation stops at what it cannot read, so nearly all it throws is about the manifest. What the disk says is not.</summary>
    public static bool IsAboutManifest(Exception exception) =>
        exception is not (IOException or UnauthorizedAccessException or CalledWrongException or OperationCanceledException or OutOfMemoryException);

    public static ReportFinding CannotMake(AppModel model, Exception exception)
    {
        var isKnown = exception is ManifestException;
        if (!isKnown)
            Console.Error.WriteLine(exception);
        return new ReportFinding(CannotGenerate, "error", model.Name(model.Manifest), null, null, null,
            isKnown ? exception.Message : $"The complete manifest could not be made: {exception.Message}",
            isKnown ? null : "Look at what was changed last in the manifest. The whole error is on stderr.");
    }

    public static EarlierModel? FindEarlier(AppModel model)
    {
        if (CompleteManifest.Read(model.Applied) is { } applied)
            return new EarlierModel(EarlierSource.LocalDatabase, applied);
        return ReadKept(model).FirstOrDefault() is { } kept ? new EarlierModel(EarlierSource.KeptVersion, kept) : null;
    }

    /// <summary>The versions in <c>manifests</c>, the newest first.</summary>
    public static IEnumerable<LintManifest> ReadKept(AppModel model)
    {
        var folder = Path.GetDirectoryName(VersionKeeper.GetKeptFile(model.Folder, "0"))!;
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "manifest.*.g.json")
                .Select(file => (File: file, Version: VersionKeeper.ReadVersion(Path.GetFileName(file)["manifest.".Length..^".g.json".Length])))
                .Where(kept => kept.Version != null)
                .OrderByDescending(kept => kept.Version, Semver.SemVersion.SortOrderComparer)
                .Select(kept => CompleteManifest.Read(kept.File)).OfType<LintManifest>()
            : [];
    }

    private static LintManifest? FindBefore(AppModel model, EarlierModel? earlier) =>
        earlier != null && VersionKeeper.ReadVersion(earlier.Manifest.Version) is { } version
            ? ReadKept(model).FirstOrDefault(kept => VersionKeeper.ReadVersion(kept.Version) is { } other && Semver.SemVersion.CompareSortOrder(other, version) < 0)
            : null;

    private static ReportFinding Describe(AppModel model, LintFinding finding)
    {
        var hasLine = finding.Position.Line > 0;
        return new ReportFinding(finding.Code, finding.Severity == LintSeverity.Error ? "error" : "warning", model.Name(finding.Position.File),
            hasLine ? finding.Position.Line : null, hasLine ? Math.Max(finding.Position.Column, 1) : null,
            finding.Path.Length == 0 ? null : finding.Path, finding.Message, string.IsNullOrEmpty(finding.Fix) ? null : finding.Fix);
    }

    /// <summary>What can only be seen when everything is worked out.</summary>
    private static IEnumerable<ReportFinding> CheckComplete(AppModel model, CompleteManifest complete, List<ReportFinding> told)
    {
        var manifest = JToken.Parse(File.ReadAllText(complete.File));
        ReportFinding Tell(string code, string path, string message, string severity = "warning") => new(code, severity, model.Name(model.Manifest), null, null, path, message, null);

        // A place that is told or turned off already is not told again.
        var off = LintSettings.Read(Path.GetDirectoryName(model.Manifest)!, [.. Linter.Rules.Select(rule => rule.Code)]).Off;
        return ManifestChecks.FindColumnsWithoutAttribute(manifest).Select(column => Tell(ColumnNamesUnknownAttribute.RuleCode, column.Path, column.Text, column.IsView ? "error" : "warning"))
            .Concat(ManifestChecks.FindEntitiesWithoutTableName(manifest).Select(entity => Tell(EntityWithoutPluralName.RuleCode, $"entities/{entity}", ManifestChecks.DescribeMissingPluralName(entity))))
            .Where(finding => told.All(other => other.Code != finding.Code || other.Path != finding.Path))
            .Where(finding => !off.Any(rule => rule.Covers(new LintFinding(finding.Code, LintSeverity.Warning, new SourcePosition(model.Manifest, 0, 0), finding.Path!, finding.Message, ""))))
            .ToArray();
    }

    /// <summary>The build makes the manifest with the other tool, and both must make the same.</summary>
    private static IEnumerable<ReportFinding> CheckTools(AppModel model)
    {
        var file = new[] { ".config/dotnet-tools.json", "dotnet-tools.json" }.Select(name => Path.Combine(model.Root, name)).FirstOrDefault(File.Exists);
        if (file == null)
            return [];

        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var versions = json.RootElement.GetProperty("tools").EnumerateObject()
                .ToDictionary(tool => tool.Name, tool => tool.Value.GetProperty("version").GetString(), StringComparer.OrdinalIgnoreCase);
            return versions.TryGetValue("eavfw", out var own) && versions.TryGetValue("eavfw.extensions.manifest.manifestenrichertool", out var other) && own != other
                ? [new ReportFinding(ToolVersionsDiffer, "warning", model.Name(file), null, null, null,
                    $"eavfw is {own}, but the tool that the build uses, eavfw.extensions.manifest.manifestenrichertool, is {other}. They may make different manifests.", "Give both the same version.")]
                : [];
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // dotnet tells that better.
            return [];
        }
    }

    public void Dispose() => Complete?.Dispose();
}
