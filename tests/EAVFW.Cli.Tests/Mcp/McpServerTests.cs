using System.Diagnostics;
using System.Text.Json;
using EAVFW.Cli.Tests.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace EAVFW.Cli.Tests.Mcp;

/// <summary>Starts the program as a client does, in a process of its own.</summary>
[TestClass]
public class McpServerTests
{
    private const string Broken = """{ "version": "1.0.0", "entities": {}, }}""";

    private static readonly string Tool = typeof(Program).Assembly.Location;

    private string _folder = "";

    [TestInitialize]
    public void MakeModel()
    {
        _folder = Directory.CreateTempSubdirectory("eavfw-mcp-").FullName;
        File.WriteAllText(Path.Combine(_folder, "manifest.json"), Broken);
    }

    [TestCleanup]
    public void RemoveModel() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public async Task The_server_has_four_tools_and_nothing_else()
    {
        await using var client = await StartAsync();

        var tools = (await client.ListToolsAsync()).ToDictionary(tool => tool.Name, tool => tool.ProtocolTool);

        CollectionAssert.AreEquivalent(new[] { "generate", "lint", "show", "new_version" }, tools.Keys.ToArray());
        Assert.IsNull(client.ServerCapabilities.Prompts);
        Assert.IsNull(client.ServerCapabilities.Resources);
        Assert.IsFalse(string.IsNullOrEmpty(client.ServerInstructions));

        foreach (var name in new[] { "lint", "show" })
            Assert.AreEqual(true, tools[name].Annotations!.ReadOnlyHint, name);
        foreach (var name in new[] { "generate", "new_version" })
        {
            Assert.AreEqual(false, tools[name].Annotations!.ReadOnlyHint, name);
            Assert.AreEqual(false, tools[name].Annotations!.DestructiveHint, name);
        }

        Assert.AreEqual(true, tools["generate"].Annotations!.IdempotentHint);
        Assert.AreEqual(false, tools["new_version"].Annotations!.IdempotentHint);

        CollectionAssert.AreEquivalent(new[] { "model" }, Arguments(tools["generate"]));
        CollectionAssert.AreEquivalent(new[] { "model", "since", "explain" }, Arguments(tools["lint"]));
        CollectionAssert.AreEquivalent(new[] { "entity", "model" }, Arguments(tools["show"]));
        CollectionAssert.AreEquivalent(new[] { "model" }, Arguments(tools["new_version"]));
        foreach (var tool in tools.Values)
            Assert.IsFalse(tool.InputSchema.TryGetProperty("required", out _), $"{tool.Name}: every argument can be left out");
    }

    [TestMethod]
    public async Task A_mistake_in_the_manifest_is_an_error_with_the_answer_of_the_command()
    {
        await using var client = await StartAsync();

        var result = await client.CallToolAsync("lint", new Dictionary<string, object?> { ["model"] = _folder });

        Assert.AreEqual(true, result.IsError);
        var report = result.StructuredContent!.Value;
        Assert.IsFalse(report.GetProperty("ok").GetBoolean());
        Assert.AreEqual("lint", report.GetProperty("command").GetString());
        Assert.AreEqual("broken-json", report.GetProperty("findings")[0].GetProperty("code").GetString());

        using var text = JsonDocument.Parse(((TextContentBlock)result.Content.Single()).Text);
        Assert.IsTrue(JsonElement.DeepEquals(report, text.RootElement));
    }

    [TestMethod]
    public async Task The_command_works_in_the_folder_of_the_server()
    {
        await using var client = await StartAsync(_folder);

        var result = await client.CallToolAsync("lint");

        Assert.AreEqual("broken-json", result.StructuredContent!.Value.GetProperty("findings")[0].GetProperty("code").GetString());
    }

    [TestMethod]
    public async Task An_entity_is_added_with_the_tools_alone()
    {
        using var app = new TestApp();
        app.Commit();
        await app.StartAsync();
        await using var client = await StartAsync(app.Root);

        var shown = await SucceedAsync("show", ("entity", "Company"));
        Assert.AreEqual("Company", shown.GetProperty("entities")[0].GetProperty("key").GetString());

        await SucceedAsync("new_version");
        Assert.IsTrue(app.Has("manifests/manifest.1.0.0.g.json"));

        app.Edit("\"entities\": {", "\"entities\": { \"Order\": { \"pluralName\": \"Orders\", \"attributes\": { \"Name\": { \"isPrimaryField\": true } } },");
        var made = await SucceedAsync("generate");
        Assert.AreEqual("add-table", made.GetProperty("changes")[0].GetProperty("kind").GetString());
        StringAssert.Contains(app.Read("obj/manifest.g.json"), "Orders");

        // Asked for at the same time, they take turns.
        await Task.WhenAll(SucceedAsync("generate"), SucceedAsync("lint"), SucceedAsync("generate"), SucceedAsync("show"));

        var rules = await SucceedAsync("lint", ("explain", "all"));
        Assert.IsTrue(rules.GetProperty("rules").GetArrayLength() > 10);

        async Task<JsonElement> SucceedAsync(string tool, params (string Name, string Value)[] arguments)
        {
            var result = await client.CallToolAsync(tool, arguments.ToDictionary(argument => argument.Name, argument => (object?)argument.Value));
            Assert.AreNotEqual(true, result.IsError, result.StructuredContent?.GetRawText());
            return result.StructuredContent!.Value;
        }
    }

    [TestMethod]
    [DataRow("lint", "model", "--help")]
    [DataRow("lint", "model", "no such folder")]
    [DataRow("generate", "model", "no such folder")]
    [DataRow("new_version", "model", "no such folder")]
    [DataRow("show", "entity", "--version")]
    [DataRow("show", "entity", "@file")]
    public async Task What_the_command_cannot_do_is_an_error_with_an_object(string tool, string argument, string value)
    {
        await using var client = await StartAsync();

        var result = await client.CallToolAsync(tool, new Dictionary<string, object?> { [argument] = value });

        Assert.AreEqual(true, result.IsError);
        Assert.IsFalse(result.StructuredContent!.Value.GetProperty("ok").GetBoolean());
        Assert.IsFalse(string.IsNullOrEmpty(result.StructuredContent!.Value.GetProperty("summary").GetString()));
    }

    /// <summary>A client can pass over a line it does not understand, so this reads the lines themselves.</summary>
    [TestMethod]
    public async Task Only_messages_of_the_protocol_are_written_to_stdout()
    {
        var start = new ProcessStartInfo("dotnet", ["exec", Tool, "mcp"])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        await SendAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
        await AnswerAsync(1);
        await SendAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        await SendAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        await AnswerAsync(2);

        using var app = new TestApp();
        app.Commit();
        var id = 3;
        foreach (var (tool, model) in new[] { "generate", "lint", "show", "new_version" }.SelectMany(tool => new[] { (tool, _folder), (tool, app.Folder) }))
        {
            await SendAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method = "tools/call", @params = new { name = tool, arguments = new { model } } }));
            var answer = await AnswerAsync(id++);
            Assert.IsTrue(answer.GetProperty("result").TryGetProperty("structuredContent", out _), answer.GetRawText());
        }

        // The server ends when the client goes away.
        process.StandardInput.Close();
        while (await process.StandardOutput.ReadLineAsync(stop.Token) is { } line)
            ReadMessage(line);
        await process.WaitForExitAsync(stop.Token);
        Assert.AreEqual(0, process.ExitCode, await errors);

        async Task SendAsync(string message)
        {
            await process.StandardInput.WriteLineAsync(message);
            await process.StandardInput.FlushAsync();
        }

        async Task<JsonElement> AnswerAsync(int number)
        {
            while (await process.StandardOutput.ReadLineAsync(stop.Token) is { } line)
            {
                var message = ReadMessage(line);
                if (message.TryGetProperty("id", out var answered) && answered.GetInt32() == number)
                    return message;
            }

            throw new AssertFailedException($"The server ended without an answer to {number}. {await errors}");
        }
    }

    private static JsonElement ReadMessage(string line)
    {
        using var message = JsonDocument.Parse(line);
        Assert.AreEqual("2.0", message.RootElement.GetProperty("jsonrpc").GetString(), line);
        return message.RootElement.Clone();
    }

    private static string[] Arguments(Tool tool) =>
        [.. tool.InputSchema.GetProperty("properties").EnumerateObject().Select(argument => argument.Name)];

    private static Task<McpClient> StartAsync(string? folder = null) =>
        McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "eavfw",
            Command = "dotnet",
            Arguments = ["exec", Tool, "mcp"],
            WorkingDirectory = folder,
        }));
}
