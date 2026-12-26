// See https://aka.ms/new-console-template for more information

using System;
using EAVFW.Extensions.Manifest.ManifestEnricherTool;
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

        var t = await _manifestMerger.MergeManifests(path);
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

        // The words "Warning:" make a build show it as a warning.
        var manifest = JToken.Parse(json.RootElement.GetRawText());
        foreach (var warning in ManifestChecks.FindUnknownColumns(manifest)
            .Concat(ManifestChecks.FindEntitiesWithoutTableName(manifest).Select(ManifestChecks.DescribeMissingPluralName)))
            console.WriteLine($"Warning: {warning}");

        return 0;
    }
}
