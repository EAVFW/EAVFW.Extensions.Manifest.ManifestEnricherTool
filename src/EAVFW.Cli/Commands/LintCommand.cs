using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text.Json.Serialization;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using LibGit2Sharp;

namespace EAVFW.Cli.Commands;

/// <summary>The answer of <c>eavfw lint --explain</c>.</summary>
public sealed record ExplainReport : CommandReport
{
    [JsonPropertyOrder(1)]
    public required IReadOnlyList<ReportRule> Rules { get; init; }
}

/// <param name="Text">The whole explanation with an example. Not there in the list of all rules.</param>
public sealed record ReportRule(string Code, string Severity, string Title, string? Text);

public sealed class LintCommand : ReportingCommand
{
    private readonly Option<string?> _model = AppModel.CreateOption();

    private readonly Option<string?> _since = new("--since", "The commit that the files in manifests/ are compared with, such as origin/main. The last commit without it");

    private readonly Option<string?> _explain = new("--explain", "Tell more about a rule, with an example. 'all' lists the rules");

    public LintCommand() : base("lint", "Look for mistakes in the manifest, the kept versions and the project. It changes nothing")
    {
        Add(_model);
        Add(_since);
        Add(_explain);
    }

    protected override async Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation)
    {
        if (arguments.GetValueForOption(_explain) is { } code)
            return Explain(code);

        var model = AppModel.Find(arguments.GetValueForOption(_model));
        var since = arguments.GetValueForOption(_since);
        if (since != null && !HasCommit(model.Folder, since))
            throw new CalledWrongException($"Git does not know '{since}' here.", "Name a commit or a branch that is on this machine. Fetch it first if it is not.");

        using var check = await ModelCheck.RunAsync(model, since ?? "HEAD", cancellation);
        var next = new List<string>();
        if (check.Errors > 0)
            next.Add($"Correct the {(check.Errors == 1 ? "error" : "errors")}, and run \"{CommandNames.Lint}\" again.");
        if (check.Findings.FirstOrDefault(finding => Linter.Rules.Any(rule => rule.Code == finding.Code)) is { } first)
            next.Add($"Read more about a rule: {CommandNames.Lint} --explain {first.Code}");

        return new CommandReport
        {
            Command = Name,
            Summary = (check.Findings.Count == 0 ? "Nothing is wrong." : $"{ReportText.Count(check.Errors, "error")}, {ReportText.Count(check.Warnings, "warning")}.") +
                (check.TurnedOff == 0 ? "" : $" {check.TurnedOff} more turned off in {LintSettings.FileName}."),
            Findings = check.Findings,
            Next = next,
            ExitCode = check.Errors > 0 ? ExitCodes.Correct : ExitCodes.Done,
        };
    }

    private ExplainReport Explain(string code)
    {
        if (code == "all")
        {
            return new ExplainReport
            {
                Command = Name,
                Summary = $"There are {Linter.Rules.Count} rules.",
                Rules = [.. Linter.Rules.Select(rule => Describe(rule, null))],
                Details = string.Concat(Linter.Rules.Select(rule => $"{rule.Code,-34} {NameOf(rule),-8} {rule.Title}\n")),
            };
        }

        if (Linter.Rules.FirstOrDefault(rule => rule.Code == code) is { } found)
        {
            var text = LintExplanation.Write(found).ReplaceLineEndings("\n");
            return new ExplainReport { Command = Name, Summary = found.Title + ".", Rules = [Describe(found, text)], Details = text };
        }

        if (GetOwnRule(code) is { } own)
            return new ExplainReport { Command = Name, Summary = own.Title + ".", Rules = [own], Details = own.Text! };

        var similar = Similar.Find(Linter.Rules.Select(rule => rule.Code), code);
        throw new CalledWrongException($"There is no rule '{code}'.{(similar == null ? "" : $" Did you mean '{similar}'?")}", $"See them all: {CommandNames.Lint} --explain all");
    }

    /// <summary>What is found outside the rules of the linter.</summary>
    private static ReportRule? GetOwnRule(string code) => code switch
    {
        ModelCheck.VersionInUse => new(code, "error", "The local database already has this version",
            $"A database runs each version once. The local database has this version with other tables, so it never gets the change.\nRun \"{CommandNames.NewVersion}\". It keeps the version the database has, and your change goes into the next one."),
        ModelCheck.CannotGenerate => new(code, "error", "The complete manifest cannot be made",
            "The generation stops here, and no rule says why with a line. Read the message, and look at what was changed last in the manifest."),
        ModelCheck.ToolVersionsDiffer => new(code, "warning", "The two tools have different versions",
            "The build makes the complete manifest with one tool, and you make it with the other. Give both the same version in dotnet-tools.json."),
        _ => null,
    };

    private static ReportRule Describe(LintRule rule, string? text) => new(rule.Code, NameOf(rule), rule.Title, text);

    private static string NameOf(LintRule rule) => rule.Severity.ToString().ToLowerInvariant();

    private static bool HasCommit(string folder, string since)
    {
        if (Repository.Discover(folder) is not { } found)
            return false;

        using var repository = new Repository(found);
        try
        {
            return repository.Lookup<Commit>(since) != null;
        }
        catch (LibGit2SharpException)
        {
            // It is not a name that a commit can have, or a short one that several have.
            return false;
        }
    }
}
