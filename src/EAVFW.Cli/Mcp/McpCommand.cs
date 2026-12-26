using System.CommandLine.Parsing;
using System.Text;
using EAVFW.Cli.Commands;
using EAVFW.Cli.Output;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EAVFW.Cli.Mcp;

/// <summary>Gives the commands to a client that has no terminal. Its input and output belong to the protocol, so everything else goes to stderr.</summary>
public sealed class McpCommand() : EavfwCommand("mcp", "Start the local MCP server, for a client without a terminal. It talks over stdin and stdout")
{
    private const string Instructions = """
        For an app made with EAVFW, where one manifest.json describes the data, the views and the forms.
        Edit manifest.json yourself. Then call generate, correct what it finds, and call it again. Do not start the app before generate succeeds.
        Call show first, to see the names that are there. Call new_version when the tables will change, best before the edit.
        Each answer has "next", which says what to do. Where it names a command, use the tool: "dotnet eavfw generate" is generate, "dotnet eavfw lint" is lint, "dotnet eavfw show" is show and "dotnet eavfw new-version" is new_version.
        The server works in the folder it was started in. If it finds no model there, give the folder of the model in "model".
        """;

    public override async Task<int> RunAsync(ParseResult arguments, CommandStreams streams, CancellationToken cancellation)
    {
        using var logs = LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Warning)
            .AddProvider(new WriterLoggerProvider(streams.Error)));

        var options = new McpServerOptions
        {
            ServerInfo = new Implementation { Name = "eavfw", Title = "EAVFW", Version = Program.Version },
            ServerInstructions = Instructions,
            ToolCollection = [.. EavfwTools.Create(new ChildCommand(streams.Error))],
        };

        await using var transport = new StreamServerTransport(streams.In, streams.Out, "eavfw", logs);
        await using var server = McpServer.Create(transport, options, logs);
        await server.RunAsync(cancellation);
        return ExitCodes.Done;
    }

    private sealed class WriterLoggerProvider(TextWriter writer) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new WriterLogger(categoryName, writer);

        public void Dispose()
        {
        }
    }

    private sealed class WriterLogger(string category, TextWriter writer) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel level) => level != LogLevel.None;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> format)
        {
            var line = new StringBuilder($"{level.ToString().ToLowerInvariant()}: {category}: {format(state, exception)}");
            if (exception != null)
                line.Append('\n').Append(exception);
            lock (writer)
                writer.WriteLine(line);
        }
    }
}
