using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using System.Reflection;
using EAVFW.Cli.Commands;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli;

public static class Program
{
    public static string Version { get; } =
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static async Task<int> Main(string[] args)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, press) =>
        {
            press.Cancel = true;
            stop.Cancel();
        };

        return await RunAsync(args, new CommandStreams(Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error), stop.Token);
    }

    /// <summary>Runs one command. Nothing but its answer is written to <see cref="CommandStreams.Out"/>.</summary>
    public static async Task<int> RunAsync(string[] args, CommandStreams streams, CancellationToken cancellation = default)
    {
        // The linter names commands in its texts, and here they are those of this program.
        CommandTexts.Current = CommandNames.ForLinter;

        // The generation and the libraries write to the console, and that is not the answer.
        var console = Console.Out;
        Console.SetOut(streams.Error);
        try
        {
            var root = new RootCommand("The command line of EAVFW. Run it as 'dotnet eavfw' in the folder of your app.") { Name = "eavfw" };
            foreach (var command in FindCommands())
                root.Add(command);

            var arguments = new CommandLineBuilder(root).UseVersionOption().UseHelp().UseTypoCorrections().Build().Parse(args);
            if (arguments.Errors.Count == 0 && arguments.CommandResult.Command is EavfwCommand chosen && !IsQuestion(arguments))
                return await chosen.RunAsync(arguments, streams, cancellation);

            if (IsQuestion(arguments) || args.Length == 0)
            {
                using var answer = new StreamWriter(streams.Out, leaveOpen: true);
                if (args.Contains("--version"))
                    await answer.WriteLineAsync(Version);
                else
                    new HelpBuilder(LocalizationResources.Instance, 120).Write(arguments.CommandResult.Command, answer);
                return ExitCodes.Done;
            }

            var name = arguments.CommandResult.Command.Name;
            var report = new CommandReport
            {
                Command = name,
                Summary = arguments.Errors.Count > 0 ? string.Join(" ", arguments.Errors.Select(error => error.Message).Distinct()) : "Name a command.",
                Next = [$"See how to call it: dotnet eavfw {(name == "eavfw" ? "" : name + " ")}--help"],
                ExitCode = ExitCodes.CalledWrong,
            };
            await ReportingCommand.WriteAsync(report, args.Contains("--json"), streams);
            return report.ExitCode;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return ExitCodes.Failed;
        }
        finally
        {
            Console.SetOut(console);
        }
    }

    public static IEnumerable<EavfwCommand> FindCommands() =>
        typeof(Program).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(EavfwCommand)) && !type.IsAbstract)
            .Select(type => (EavfwCommand)Activator.CreateInstance(type)!)
            .OrderBy(command => command.Name, StringComparer.Ordinal);

    private static bool IsQuestion(ParseResult arguments) =>
        arguments.Tokens.Any(token => token.Value is "--help" or "-h" or "-?" or "--version");
}
