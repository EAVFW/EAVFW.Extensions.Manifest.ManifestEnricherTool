using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

/// <summary>A small app in a temporary folder. The tests change its manifest and look at what a command says and writes.</summary>
public sealed class TestApp : IDisposable
{
    public const string Manifest = """
        {
          // Comments stay when the version is raised.
          "version": "1.0.0",
          "entities": {
            "Company": {
              "pluralName": "Companies",
              "attributes": {
                "Name": { "isPrimaryField": true, "type": { "type": "string", "maxLength": 100 } },
                "Tel": { "type": { "type": "string", "maxLength": 40 } },
                "City": { "type": "string" }
              },
              "views": { "All Companies": { "columns": { "Name": {}, "City": {} } } }
            },
            "Contact": {
              "pluralName": "Contacts",
              "attributes": {
                "Name": { "isPrimaryField": true },
                "Company": { "type": { "type": "lookup", "referenceType": "Company" } }
              }
            }
          }
        }
        """;

    public TestApp(string manifest = Manifest)
    {
        Directory.CreateDirectory(Path.Combine(Root, "apps", "Crm.AppHost"));
        Write("apps/Crm.AppHost/AppHost.cs", """builder.AddEAVFWApp<Crm_Portal>("portal").WithSqliteDB();""");
        Write("package.json", "{}");
        AddModel("Crm.Models", manifest);
    }

    /// <summary>With the links followed, as the current folder is.</summary>
    public string Root { get; } = Directory.CreateTempSubdirectory("eavfw-app-").FullName;

    public string Folder => Path.Combine(Root, "src", "Crm.Models");

    public string ManifestText
    {
        get => Read("manifest.json");
        set => File.WriteAllText(Path.Combine(Folder, "manifest.json"), value);
    }

    public void AddModel(string name, string manifest)
    {
        var folder = Path.Combine(Root, "src", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);
        File.WriteAllText(Path.Combine(folder, $"{name}.csproj"), "<Project><PropertyGroup><CustomizationPrefix>Crm</CustomizationPrefix></PropertyGroup></Project>");
    }

    /// <summary>Changes one place in the manifest.</summary>
    public void Edit(string old, string @new)
    {
        Assert.AreEqual(2, ManifestText.Split(old).Length, $"'{old}' is not there once");
        ManifestText = ManifestText.Replace(old, @new);
    }

    /// <summary>From the folder of the model.</summary>
    public string Read(string file) => File.ReadAllText(Path.Combine(Folder, file));

    public bool Has(string file) => File.Exists(Path.Combine(Folder, file));

    /// <summary>From the root of the app.</summary>
    public void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Root, file))!);
        File.WriteAllText(Path.Combine(Root, file), text);
    }

    public Task<(int Code, string Out, string Error)> RunAsync(string command, params string[] args) =>
        Cli.RunAsync([command, "--model", Folder, .. args]);

    public async Task<string> SucceedAsync(string command, params string[] args)
    {
        var (code, answer, error) = await RunAsync(command, args);
        Assert.AreEqual(0, code, answer + error);
        return answer;
    }

    /// <summary>What the hosting package does after it has changed the tables.</summary>
    public async Task StartAsync()
    {
        await SucceedAsync("generate");
        File.Copy(Path.Combine(Folder, "obj", "manifest.g.json"), Path.Combine(Folder, "obj", "manifest.applied.g.json"), overwrite: true);
    }

    public void Commit()
    {
        if (!Repository.IsValid(Root))
            Repository.Init(Root);
        Write(".gitignore", "obj/\n");
        using var repository = new Repository(Root);
        LibGit2Sharp.Commands.Stage(repository, "*");
        var author = new Signature("Dev Example", "dev@example.test", DateTimeOffset.Now);
        repository.Commit("The model", author, author);
    }

    /// <summary>Every file with what is in it, so that nothing can change without a trace.</summary>
    public string Picture() => string.Join('\n', Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}"))
        .Order(StringComparer.Ordinal)
        .Select(file => $"{Path.GetRelativePath(Root, file)} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))} {File.GetLastWriteTimeUtc(file):O}"));

    public void Dispose()
    {
        // Git makes its files read-only, and Windows does not delete those.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>Compares an answer with a file in <c>Expected</c>. With EAVFW_WRITE_EXPECTED the file is written, and one reads what changed in it.</summary>
    public static void AssertExpected(string name, string answer, [CallerFilePath] string source = "")
    {
        answer = answer.ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("EAVFW_WRITE_EXPECTED") is { Length: > 0 })
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(source)!, "Expected", name), answer);
        else
            Assert.AreEqual(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Commands", "Expected", name)).ReplaceLineEndings("\n"), answer, name);
    }
}
