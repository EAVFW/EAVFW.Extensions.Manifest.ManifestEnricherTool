using System.CommandLine.Parsing;
using EAVFW.Cli.Commands;
using EAVFW.Cli.Output;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace EAVFW.Cli.Mcp;

/// <summary>Starts the local MCP server. It talks over stdin and stdout, and logs to stderr only.</summary>
public sealed class McpCommand() : EavfwCommand("mcp", "Start the local MCP server, for a client that has no terminal")
{
    public override async Task<int> RunAsync(ParseResult arguments, CommandStreams streams, CancellationToken cancellation)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services
            .AddMcpServer(server => server.ServerInfo = new Implementation { Name = "eavfw", Version = Program.Version })
            .WithStreamServerTransport(streams.In, streams.Out);

        await builder.Build().RunAsync(cancellation);
        return ExitCodes.Done;
    }
}
