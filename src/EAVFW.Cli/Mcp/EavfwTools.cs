using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EAVFW.Cli.Mcp;

/// <summary>The tools. Each runs the command of the same name and returns its JSON.</summary>
internal sealed class EavfwTools(ChildCommand child)
{
    private const string Model = "The folder with manifest.json, such as /work/crm/src/Crm.Models. Only needed when the server was not started in the app, or the app has more than one model.";

    /// <summary>One at a time, so that a check does not read files that are being written.</summary>
    private readonly SemaphoreSlim _turn = new(1, 1);

    public static IEnumerable<McpServerTool> Create(ChildCommand child)
    {
        var tools = new EavfwTools(child);
        return
        [
            McpServerTool.Create(tools.Generate),
            McpServerTool.Create(tools.Lint),
            McpServerTool.Create(tools.Show),
            McpServerTool.Create(tools.NewVersion),
        ];
    }

    [McpServerTool(Name = "generate", Title = "Generate", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Check manifest.json, make the complete manifest from it, and say what changes in the tables. Call it after each edit of the manifest. With an error it writes nothing and says what to correct. It does not change the database.")]
    private Task<CallToolResult> Generate([Description(Model)] string? model = null, CancellationToken cancellation = default) =>
        RunAsync("generate", writes: true, cancellation, ("--model", model));

    [McpServerTool(Name = "lint", Title = "Lint", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Look for mistakes in the manifest, the kept versions and the project files, and say what to write instead. Changes nothing.")]
    private Task<CallToolResult> Lint(
        [Description(Model)] string? model = null,
        [Description("The commit that the kept versions are compared with, such as origin/main. The last commit without it.")] string? since = null,
        [Description("The code of a rule, such as column-names-unknown-attribute, to read more about it. 'all' lists the rules. Nothing is checked then.")] string? explain = null,
        CancellationToken cancellation = default) =>
        RunAsync("lint", writes: false, cancellation, ("--model", model), ("--since", since), ("--explain", explain));

    [McpServerTool(Name = "show", Title = "Show", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Show the entities of the app and the versions of the model. With an entity: its table, and each attribute with its column, its name in the API and its type, and the views and forms. Changes nothing.")]
    private Task<CallToolResult> Show(
        [Description("The key of an entity in the manifest, such as Company. All entities without it.")] string? entity = null,
        [Description(Model)] string? model = null,
        CancellationToken cancellation = default) =>
        RunAsync("show", writes: false, cancellation, ("--model", model), (null, entity));

    [McpServerTool(Name = "new_version", Title = "Begin a new version", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Keep this version of the model in the folder manifests, and begin the next in manifest.json. Call it when the tables will change, best before the edit. Your other edits in manifest.json stay.")]
    private Task<CallToolResult> NewVersion([Description(Model)] string? model = null, CancellationToken cancellation = default) =>
        RunAsync("new-version", writes: true, cancellation, ("--model", model));

    /// <param name="arguments">Options with their values, and with null as the name an argument. Those without a value are left out.</param>
    private async Task<CallToolResult> RunAsync(string command, bool writes, CancellationToken cancellation, params (string? Name, string? Value)[] arguments)
    {
        var given = arguments.Where(argument => !string.IsNullOrWhiteSpace(argument.Value)).ToArray();

        await _turn.WaitAsync(cancellation);
        try
        {
            var (report, exitCode) = await child.RunAsync(
                [
                    command,
                    "--json",
                    // Written in one piece, and after "--", so that no value is read as an option.
                    .. given.Where(argument => argument.Name != null).Select(argument => $"{argument.Name}={argument.Value}"),
                    .. given.Where(argument => argument.Name == null).SelectMany(argument => new[] { "--", argument.Value! }),
                ],
                // Half a new version is worse than a late answer.
                writes ? CancellationToken.None : cancellation);

            return new CallToolResult
            {
                IsError = exitCode != Output.ExitCodes.Done,
                StructuredContent = report,
                Content = [new TextContentBlock { Text = report.GetRawText() }],
            };
        }
        finally
        {
            _turn.Release();
        }
    }
}
