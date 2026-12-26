using System.CommandLine;
using System.CommandLine.Parsing;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Semver;

namespace EAVFW.Cli.Commands;

/// <summary>Keeps the version that the databases have, and begins the next. Edits that are in the manifest already go into the new one.</summary>
public sealed class NewVersionCommand : ReportingCommand
{
    private readonly Option<string?> _model = AppModel.CreateOption();

    public NewVersionCommand() : base("new-version", "Keep this version of the model in manifests/, and begin the next in manifest.json. Your other edits stay") => Add(_model);

    protected override async Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation)
    {
        var model = AppModel.Find(arguments.GetValueForOption(_model));
        var (root, findings) = ManifestReader.Read(model.Manifest);
        if (root == null)
        {
            return Stop("The manifest cannot be read.", $"Correct it, and run \"{CommandNames.NewVersion}\" again.",
                [.. findings.Select(finding => new ReportFinding(finding.Code, "error", model.Name(model.Manifest), finding.Position.Line, finding.Position.Column, null, finding.Message, finding.Fix))]);
        }

        if (VersionKeeper.ReadVersion(root["version"]?.Written) is not { } version)
            return Stop("The manifest has no version like 1.0.0.", $"Write one at the top of {model.Name(model.Manifest)}, such as \"version\": \"1.0.0\", and run this again.");

        var kept = VersionKeeper.GetKeptFile(model.Folder, version.ToString());
        if (File.Exists(kept))
        {
            // Somebody kept it by hand, and it must not change.
            ManifestText.SetVersion(model.Manifest, VersionKeeper.GetNext(version).ToString());
            return await FinishAsync(model, version, $"{model.Name(kept)} was there already.", [model.Manifest], cancellation);
        }

        var applied = VersionKeeper.ReadVersion(CompleteManifest.Read(model.Applied)?.Version);
        if (applied == version)
        {
            VersionKeeper.Begin(model.Folder, model.Manifest, model.Applied, version);
            return await FinishAsync(model, version, "It is kept as the local database has it.", [kept, model.Manifest], cancellation);
        }

        if (model.ReadLastCommit() is { } files && ManifestReader.Parse(model.Manifest, files[Path.GetFileName(model.Manifest)]).Root is { } committed &&
            VersionKeeper.ReadVersion(committed["version"]?.Written) == version)
        {
            CompleteManifest complete;
            try
            {
                complete = await MakeAsync(model, files, cancellation);
            }
            catch (Exception exception) when (ModelCheck.IsAboutManifest(exception))
            {
                return Stop("Nothing is written: the complete manifest of the last commit cannot be made.",
                    $"Correct the manifest, commit it, and run \"{CommandNames.NewVersion}\" again.", ModelCheck.CannotMake(model, exception));
            }

            using (complete)
                VersionKeeper.Begin(model.Folder, model.Manifest, complete.File, version);
            return await FinishAsync(model, version, "It is kept as it is in the last commit.", [kept, model.Manifest], cancellation);
        }

        if (applied != null && SemVersion.CompareSortOrder(applied, version) < 0)
        {
            return new GenerateReport
            {
                Command = Name,
                Summary = $"{version} is begun already, and the local database does not have it. Go on.",
                Next = [$"Edit the manifest, and run \"{CommandNames.Generate}\"."],
            };
        }

        return Stop($"{version} is begun and not committed, and I cannot see if a database has it.",
            $"If the app was started since, commit first and run \"{CommandNames.NewVersion}\" again. If not, go on.");
    }

    private static CommandReport Stop(string summary, string next, params ReportFinding[] findings) =>
        new GenerateReport { Command = "new-version", Summary = summary, Next = [next], Findings = findings, ExitCode = ExitCodes.Correct };

    private static async Task<CommandReport> FinishAsync(AppModel model, SemVersion version, string how, string[] written, CancellationToken cancellation)
    {
        var made = await GenerateCommand.RunAsync(model, CancellationToken.None);
        var begun = $"Began version {VersionKeeper.GetNext(version)}. Version {version} is in {model.Name(VersionKeeper.GetKeptFile(model.Folder, version.ToString()))}. {how}";
        return made with
        {
            Command = "new-version",
            Summary = made.Ok ? begun : $"{begun} {made.Summary}",
            Written = [.. written.Select(model.Name), .. made.Written],
            Next = made.Ok
                ?
                [
                    .. made.Changes.Any(TableChanges.ChangesDatabase) ? made.Next : [$"Edit the manifest, and run \"{CommandNames.Generate}\"."],
                    "Commit the file in manifests/ together with your change.",
                ]
                : made.Next,
        };
    }

    /// <summary>Makes the complete manifest of the last commit, from a copy of its files.</summary>
    private static async Task<CompleteManifest> MakeAsync(AppModel model, IReadOnlyDictionary<string, string> files, CancellationToken cancellation)
    {
        var folder = Directory.CreateTempSubdirectory("eavfw-commit-").FullName;
        try
        {
            foreach (var (name, text) in files)
                await File.WriteAllTextAsync(Path.Combine(folder, name), text, cancellation);
            return await CompleteManifest.MakeAsync(Path.Combine(folder, Path.GetFileName(model.Manifest)), model.Folder, await model.GetPrefixAsync(cancellation));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
