using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli.Commands;

/// <summary>The answer of <c>eavfw generate</c> and <c>eavfw new-version</c>.</summary>
public record GenerateReport : CommandReport
{
    /// <summary>What <see cref="CommandReport.Changes"/> are compared with. Not there when everything is new.</summary>
    [JsonPropertyOrder(1)]
    public ComparedWith? ComparedWith { get; init; }
}

/// <param name="Source"><c>local-database</c> or <c>kept-version</c>.</param>
public sealed record ComparedWith(string Source, string? Version);

public sealed class GenerateCommand : ReportingCommand
{
    /// <summary>The rule of the linter for a version that is kept already.</summary>
    internal const string VersionNotRaisedCode = "version-not-raised";

    private readonly Option<string?> _model = AppModel.CreateOption();

    public GenerateCommand() : base("generate", "Check the manifest, make the complete one, and say what changes in the tables. With an error it writes nothing") => Add(_model);

    protected override Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation) =>
        RunAsync(AppModel.Find(arguments.GetValueForOption(_model)), cancellation);

    internal static async Task<CommandReport> RunAsync(AppModel model, CancellationToken cancellation)
    {
        using var check = await ModelCheck.RunAsync(model, "HEAD", cancellation, LintSubject.Manifest, LintSubject.Versions);
        var report = new GenerateReport
        {
            Command = "generate",
            Summary = "",
            Findings = check.Findings,
            Changes = check.Changes,
            ComparedWith = check.Earlier is { } earlier && check.Complete != null
                ? new ComparedWith(earlier.Source == EarlierSource.LocalDatabase ? "local-database" : "kept-version", earlier.Manifest.Version)
                : null,
            Details = Describe(check),
        };

        if (check.Errors > 0)
        {
            return report with
            {
                Summary = $"Not made: {ReportText.Count(check.Errors, "error")} in the manifest.",
                Next =
                [
                    check.Findings.Where(finding => finding.Severity == "error").All(finding => finding.Code is ModelCheck.VersionInUse or VersionNotRaisedCode)
                        ? $"Run \"{CommandNames.NewVersion}\". It makes the complete manifest too. Do not start the app before that."
                        : $"Correct {(check.Errors == 1 ? "it" : "them")}, and run \"{CommandNames.Generate}\" again. Do not start the app before that.",
                ],
                ExitCode = ExitCodes.Correct,
            };
        }

        cancellation.ThrowIfCancellationRequested();
        var before = CompleteManifest.Read(model.Complete);
        var made = check.Complete!;
        var written = made.MoveTo(Path.GetDirectoryName(model.Complete)!);
        return report with
        {
            Summary = written.Count == 0
                ? $"{model.Name(model.Complete)}, version {made.Manifest.Version}, is up to date."
                : $"Made {model.Name(model.Complete)}, version {made.Manifest.Version}.",
            Written = [.. written.Select(model.Name)],
            Next = [.. GetNext(model, check, before, made.Manifest, written.Count > 0)],
        };
    }

    private static string Describe(ModelCheck check)
    {
        if (check.Complete == null)
            return "";

        var version = check.Earlier?.Manifest.Version;
        var with = check.Earlier?.Source switch
        {
            EarlierSource.LocalDatabase => $"compared with version {version} in the local database",
            EarlierSource.KeptVersion => $"compared with version {version}, the newest in manifests/. What the local database has is not known",
            _ => "all new, as there is no earlier version to compare with",
        };
        if (check.Changes.Count == 0)
            return $"No changes in the tables, {with}.";

        var text = new StringBuilder($"Tables, {with}:\n");
        var names = check.Changes.Select(change => change.Column == null ? change.Table ?? change.Path : $"{change.Table}.{change.Column}").ToArray();
        var width = Math.Min(names.Max(name => name.Length), 40);
        foreach (var (name, change) in names.Zip(check.Changes))
            text.Append($"  {GetSign(change.Kind)} {name.PadRight(width)}  {change.Note}\n");
        return text.ToString();
    }

    private static char GetSign(string kind) => kind switch
    {
        TableChanges.AddTable or TableChanges.AddColumn or TableChanges.RequiredLater => '+',
        TableChanges.UnusedTable or TableChanges.UnusedColumn => '-',
        TableChanges.NoEffect => '=',
        _ => '~',
    };

    private static IEnumerable<string> GetNext(AppModel model, ModelCheck check, LintManifest? before, LintManifest after, bool isWritten)
    {
        if (check.ChangesDatabase)
        {
            yield return "Start the app again with \"aspire start\". The tables are changed when it starts.";
            if (NeedsScript(model))
                yield return "A new SQL Server database gets the tables at start. One that has tables needs the script: npm run eavfw-gen-migrations";
        }
        else if (isWritten && (before == null || NeedsStart(before, after)))
        {
            yield return "Start the app again with \"aspire start\".";
        }
        else if (isWritten)
        {
            yield return "Load the page again, if you use \"Open the app with hot reload\" in the dashboard. If not, start the app again with \"aspire start\".";
        }
    }

    /// <summary>The server reads the entities and their attributes when it starts. Views and forms are for the browser.</summary>
    private static bool NeedsStart(LintManifest before, LintManifest after) =>
        before.Version != after.Version ||
        before.Entities.Count != after.Entities.Count ||
        after.Entities.Any(entity => before.FindEntity(entity.Key) is not { } earlier ||
            !ManifestExpander.IsSame(earlier.Node["attributes"], entity.Node["attributes"]) || !Same(earlier.Node["keys"], entity.Node["keys"]));

    private static bool Same(ManifestNode? one, ManifestNode? other) => ManifestExpander.IsSame(one, other);

    /// <summary>A SQL Server database that has tables is left alone at start, unless the AppHost says otherwise.</summary>
    private static bool NeedsScript(AppModel model)
    {
        var uses = new ProjectFiles(model.Folder).AppHostCode.SelectMany(file => file.Find(new Regex(@"\.WithSqlServerDB\s*\([^;]*"))).ToArray();
        return uses.Length > 0
            ? uses.Any(use => !Regex.IsMatch(use.Match.Value, @"\bupgradeOnStart\s*:\s*true\b"))
            : "SqlServer".Equals(model.DataSource, StringComparison.OrdinalIgnoreCase);
    }
}
