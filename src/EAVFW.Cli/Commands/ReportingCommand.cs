using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text;
using EAVFW.Cli.Output;

namespace EAVFW.Cli.Commands;

/// <summary>A command that ends with a <see cref="CommandReport"/>, as text or with <c>--json</c>.</summary>
public abstract class ReportingCommand : EavfwCommand
{
    public static readonly Option<bool> Json = new("--json", "Answer with one JSON object");

    protected ReportingCommand(string name, string description) : base(name, description) => Add(Json);

    /// <summary>Throw <see cref="CalledWrongException"/> when the command cannot work with these arguments.</summary>
    protected abstract Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation);

    public sealed override async Task<int> RunAsync(ParseResult arguments, CommandStreams streams, CancellationToken cancellation)
    {
        CommandReport report;
        try
        {
            report = await RunAsync(arguments, cancellation);
        }
        catch (CalledWrongException exception)
        {
            report = new CommandReport { Command = Name, Summary = exception.Message, Next = exception.Next, ExitCode = ExitCodes.CalledWrong };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await streams.Error.WriteLineAsync(exception.ToString());
            report = new CommandReport
            {
                Command = Name,
                Summary = $"eavfw itself failed: {exception.Message}",
                Next = ["Stop, and tell the user. The whole error is on stderr."],
                ExitCode = ExitCodes.Failed,
            };
        }

        await WriteAsync(report, arguments.GetValueForOption(Json), streams);
        return report.ExitCode;
    }

    internal static async Task WriteAsync(CommandReport report, bool asJson, CommandStreams streams)
    {
        var text = asJson ? report.ToJson() + "\n" : ReportText.Write(report);
        await streams.Out.WriteAsync(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text));
        await streams.Out.FlushAsync();
    }
}

/// <summary>The command was called wrong, or there is no model where it was looked for.</summary>
public sealed class CalledWrongException(string message, params string[] next) : Exception(message)
{
    public IReadOnlyList<string> Next { get; } = next;
}
