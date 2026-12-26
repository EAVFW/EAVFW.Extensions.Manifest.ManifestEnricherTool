using System;
using System.CommandLine;
using System.CommandLine.IO;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

/// <summary>A project in a folder of its own, for one test.</summary>
public sealed class LintProject : IDisposable
{
    private const string Plain = """
        { "version": "1.0.1", "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }
        } } } }
        """;

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("eavfw-lint-");

    public LintProject(string manifest = Plain) => Write("Crm.sln", "").Write("src/Crm.Models/manifest.json", manifest);

    public string Root => _folder.FullName;

    public string Models => Path.Combine(Root, "src", "Crm.Models");

    /// <summary>The project of an example, with the wrong or the right side of it.</summary>
    public static LintProject From(LintExample example, bool isRight)
    {
        var shown = isRight ? example.Right : example.Wrong;
        var project = example.File == null ? new LintProject(shown) : new LintProject().Write(example.File, shown);
        foreach (var (name, text) in example.Others ?? new Dictionary<string, string>())
            project.Write(name, text);
        if (example.Kept != null)
            project.Write("src/Crm.Models/manifests/manifest.1.0.0.g.json", example.Kept);
        if ((isRight ? example.RightSettings ?? example.Settings : example.Settings) is { } settings)
            project.Write($"src/Crm.Models/{LintSettings.FileName}", settings);
        return project;
    }

    public LintProject Write(string name, string text)
    {
        var file = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        return this;
    }

    public LintResult Lint(string since = "HEAD") => Linter.Run(Models, since: since);

    /// <summary>Runs the command as in a terminal.</summary>
    public async Task<(int Code, string Out, string Error)> Run(params string[] arguments)
    {
        var console = new TestConsole();
        var code = await new LintCommand().InvokeAsync([Models, .. arguments], console);
        return (code, console.Out.ToString(), console.Error.ToString());
    }

    public void Dispose()
    {
        // Git writes files that Windows does not delete before this.
        foreach (var file in _folder.GetFiles("*", SearchOption.AllDirectories).Where(file => file.IsReadOnly))
            file.IsReadOnly = false;
        _folder.Delete(recursive: true);
    }
}
