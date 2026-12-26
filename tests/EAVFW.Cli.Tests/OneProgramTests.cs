using System.IO.Pipelines;
using System.Text.Json;
using EAVFW.Cli.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace EAVFW.Cli.Tests;

/// <summary>The manifest tool, the MCP server and the skill are in the same program, with packages of different ages.</summary>
[TestClass]
public class OneProgramTests
{
    [TestMethod]
    public async Task A_command_uses_the_linter_of_the_manifest_tool()
    {
        var folder = Directory.CreateTempSubdirectory("eavfw-cli-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "manifest.json"), """{ "version": "1.0.0", "entities": {}, }}""");

            var (code, answer, _) = await Cli.RunAsync("lint", "--model", folder, "--json");

            Assert.AreEqual(1, code, answer);
            using var json = JsonDocument.Parse(answer);
            Assert.AreEqual("broken-json", json.RootElement.GetProperty("findings")[0].GetProperty("code").GetString());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task The_server_answers()
    {
        var toServer = new Pipe();
        var toClient = new Pipe();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var server = Program.RunAsync(["mcp"], new CommandStreams(toServer.Reader.AsStream(), toClient.Writer.AsStream(), TextWriter.Null), stop.Token);

        await using (var client = await McpClient.CreateAsync(new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()), cancellationToken: stop.Token))
            Assert.AreEqual("eavfw", client.ServerInfo.Name);

        await toServer.Writer.CompleteAsync();
        await server;
    }

    [TestMethod]
    public void The_skill_is_in_the_program() =>
        CollectionAssert.Contains(typeof(Program).Assembly.GetManifestResourceNames(), "skill/SKILL.md");
}
