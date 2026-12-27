// See https://aka.ms/new-console-template for more information

using System;
using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.IO;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class App : System.CommandLine.RootCommand
{
    public Option<FileInfo> Path = new Option<FileInfo>("--path", "The manifest you write");
    public Option<string> Prefix = new Option<string>(new string[] { "--customizationprefix" }, "The text [customizationprefix()] stands for in the manifest");

    private readonly ILogger<App> logger;
    private readonly IManifestEnricher manifestEnricher;
    private readonly IManifestMerger _manifestMerger;

    public App(ILogger<App> logger, IEnumerable<Command> commands, IManifestEnricher manifestEnricher, IManifestMerger manifestMerger) : base(
        $"Generating Manifest: v{Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}")
    {
        this.logger = logger;
        this.manifestEnricher = manifestEnricher;
        _manifestMerger = manifestMerger ?? throw new ArgumentNullException(nameof(manifestMerger));
        Path.IsRequired = true;

        Add(Path);
        Add(Prefix);

        foreach (var command in commands)
            Add(command);

        Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
    }

    public async Task<int> Run(ParseResult parseResult, IConsole console)
    {
        var path = parseResult.GetValueForOption(Path);
        var customizationprefix = parseResult.GetValueForOption(Prefix);

        console.WriteLine(Description);

        var (mistakes, warnings) = FindMistakes(path);
        JToken t;
        try
        {
            t = await _manifestMerger.MergeManifests(path);
        }
        catch (JsonReaderException exception)
        {
            var broken = mistakes.Where(finding => finding.Code == BrokenJson.RuleCode).ToArray();
            foreach (var finding in broken)
                console.Error.WriteLine(LintReport.WriteForBuild(finding, LintSeverity.Error));
            if (broken.Length == 0)
                console.Error.WriteLine($"{path.Name}: error: {exception.Message}");
            return 1;
        }

        // An app that was built yesterday must not stop today, so what the linter calls an error is a warning here.
        foreach (var finding in mistakes)
            console.WriteLine(LintReport.WriteForBuild(finding, LintSeverity.Warning));

        JsonDocument json;
        try
        {
            json = await manifestEnricher.LoadJsonDocumentAsync(t, customizationprefix, logger);
        }
        catch (ManifestException exception)
        {
            // The words "error:" make a build show it as an error.
            console.Error.WriteLine($"{path.Name}: error: {exception.Message}");
            return 1;
        }
        catch (Exception exception) when (mistakes.Count > 0)
        {
            logger.LogDebug(exception, "The complete manifest could not be made");
            console.Error.WriteLine($"{path.Name}: error: The complete manifest could not be made. Correct the {(mistakes.Count == 1 ? "mistake" : "mistakes")} above first.");
            return 1;
        }

        // The words "Warning:" make a build show it as a warning.
        var manifest = JToken.Parse(json.RootElement.GetRawText());
        var told = mistakes.Where(finding => finding.Code == EntityWithoutPluralName.RuleCode).Select(finding => finding.Path).ToHashSet();
        foreach (var warning in ManifestChecks.FindUnknownColumns(manifest)
            .Concat(ManifestChecks.FindEntitiesWithoutTableName(manifest).Where(entity => !told.Contains($"entities/{entity}")).Select(ManifestChecks.DescribeMissingPluralName)))
            console.WriteLine($"Warning: {warning}");

        if (warnings > 0)
            console.WriteLine($"The linter has {warnings} more to say. Run '{CommandTexts.Current.Lint}' with the folder of the manifest to see it.");

        return 0;
    }

    /// <summary>The errors that <c>lint</c> finds in the manifest, and the number of its warnings, without a look at the rest of the project.</summary>
    private (IReadOnlyList<LintFinding> Mistakes, int Warnings) FindMistakes(FileInfo path)
    {
        try
        {
            // Columns that are not attributes are told below, from the complete manifest.
            var result = Linter.Run(path.DirectoryName, path.Name, subjects: [LintSubject.Manifest, LintSubject.Versions]);
            return ([.. result.Findings.Where(finding => finding.Severity == LintSeverity.Error && finding.Code != ColumnNamesUnknownAttribute.RuleCode)], result.Findings.Count(finding => finding.Severity == LintSeverity.Warning && finding.Code != ColumnNamesUnknownAttribute.RuleCode));
        }
        catch (Exception exception)
        {
            // The manifest is made without the linter as well.
            logger.LogDebug(exception, "The manifest could not be checked");
            return ([], 0);
        }
    }
}
