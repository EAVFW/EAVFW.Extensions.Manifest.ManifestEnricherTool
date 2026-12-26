using System.CommandLine;
using System.CommandLine.Parsing;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli.Commands;

public sealed class LintCommand : ReportingCommand
{
    private readonly Option<string> _model = new("--model", () => ".", "The folder of the model, such as src/MyApp.Models");

    public LintCommand() : base("lint", "Look for mistakes in the manifest and the project. It changes nothing") => Add(_model);

    protected override Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation)
    {
        var folder = Path.GetFullPath(arguments.GetValueForOption(_model)!);
        if (!File.Exists(Path.Combine(folder, "manifest.json")))
            throw new CalledWrongException($"There is no manifest.json in {folder}.", "Name the folder of the model with --model.");

        var result = Linter.Run(folder);
        return Task.FromResult(new CommandReport
        {
            Command = Name,
            Summary = $"{result.Errors} errors, {result.Warnings} warnings.",
            Findings = [.. result.Findings.Select(finding => new ReportFinding(finding.Code, finding.Severity.ToString().ToLowerInvariant(),
                Path.GetRelativePath(folder, finding.Position.File), finding.Position.Line, finding.Position.Column, finding.Path, finding.Message, finding.Fix))],
            ExitCode = result.Errors > 0 ? ExitCodes.Correct : ExitCodes.Done,
        });
    }
}
