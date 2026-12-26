using System.CommandLine;
using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;
using LibGit2Sharp;

namespace EAVFW.Cli.Commands;

/// <summary>The model of an app: the folder with <c>manifest.json</c>, and what the project beside it says about it.</summary>
/// <param name="Folder">The whole path of the folder of the model, such as <c>/work/crm/src/Crm.Models</c>.</param>
/// <param name="Manifest">The whole path of the manifest one writes.</param>
/// <param name="Project">The whole path of the .csproj, or null without one.</param>
public sealed record AppModel(string Folder, string Manifest, string? Project)
{
    private static readonly string[] NextWithFolder = ["Name the folder of the model, for example: --model src/MyApp.Models"];

    /// <summary>The root of the app. Files are named from here.</summary>
    public string Root { get; } = FindRoot(Folder);

    public string Complete => Path.Combine(Folder, "obj", "manifest.g.json");

    /// <summary>What the local database was given. The hosting package writes it after it has changed the tables.</summary>
    public string Applied => Path.Combine(Folder, "obj", "manifest.applied.g.json");

    public static Option<string?> CreateOption() => new("--model", "The folder of the model, such as src/MyApp.Models. Only needed outside the app, or with more than one model");

    /// <summary>From the root of the app, with <c>/</c>.</summary>
    public string Name(string file) => Path.GetRelativePath(Root, file).Replace('\\', '/');

    /// <param name="named">What was given with <c>--model</c>, or null to look at and above the current folder.</param>
    public static AppModel Find(string? named) => named switch
    {
        null => FindHere(),
        "" => throw new CalledWrongException("--model has no folder.", NextWithFolder),
        _ => FindIn(Path.TrimEndingDirectorySeparator(Path.GetFullPath(named)), named),
    };

    /// <summary>The text that <c>[customizationprefix()]</c> stands for. Null when nothing says it.</summary>
    public async Task<string?> GetPrefixAsync(CancellationToken cancellation)
    {
        if (Project == null)
            return null;

        var written = Read(Project, "CustomizationPrefix");
        if (written.Length == 1 && !written[0].Contains("$("))
            return written[0];

        // It is worked out from something else, or stands in a file for several projects.
        var isUsed = written.Length > 0 || EAVFW.Extensions.Manifest.ManifestEnricherTool.ManifestMerger.GetManifestFiles(Path.GetDirectoryName(Manifest)!).Append(Manifest)
            .Any(file => File.Exists(file) && File.ReadAllText(file).Contains("customizationprefix", StringComparison.OrdinalIgnoreCase));
        return isUsed ? await AskBuildAsync(Project, "CustomizationPrefix", cancellation) : null;
    }

    /// <summary>What the project says is the kind of database, or null.</summary>
    public string? DataSource => Project == null ? null : Read(Project, "EAVFWDataSource").LastOrDefault();

    private static AppModel FindHere()
    {
        var current = Directory.GetCurrentDirectory();
        if (Open(current) is { } here)
            return here;

        for (var folder = current; folder != null; folder = Path.GetDirectoryName(folder))
        {
            if (folder != current && FindProject(folder) != null && Open(folder) is { } around)
                return around;

            var found = FindInSource(folder);
            if (found.Length > 0)
                return Single(found);

            if (IsTopOfRepository(folder))
                break;
        }

        throw new CalledWrongException("There is no model here: no manifest.json in this folder, and none in src/*/ of a folder above it.", NextWithFolder);
    }

    private static AppModel FindIn(string folder, string named)
    {
        if (File.Exists(folder))
            folder = Path.GetDirectoryName(folder)!;
        if (!Directory.Exists(folder))
            throw new CalledWrongException($"There is no folder '{named}'.", NextWithFolder);

        if (Open(folder) is { } model)
            return model;

        var found = FindInSource(folder);
        return found.Length > 0 ? Single(found) : throw new CalledWrongException($"There is no manifest.json in '{named}'.", NextWithFolder);
    }

    private static AppModel Single(string[] folders) => folders.Length == 1
        ? Open(folders[0])!
        : throw new CalledWrongException(
            $"There are {folders.Length} models here: {string.Join(", ", folders.Select(Relative))}.",
            [$"Say which one, for example: --model {Relative(folders[0])}"]);

    private static string Relative(string folder) => Path.GetRelativePath(Directory.GetCurrentDirectory(), folder).Replace('\\', '/');

    private static string[] FindInSource(string folder)
    {
        var source = Path.Combine(folder, "src");
        return Directory.Exists(source)
            ? [.. Directory.EnumerateDirectories(source).Where(inner => FindProject(inner) != null && Open(inner) != null).Order(StringComparer.Ordinal)]
            : [];
    }

    /// <returns>Null when there is no manifest in the folder.</returns>
    private static AppModel? Open(string folder)
    {
        var project = FindProject(folder);
        var named = project == null ? null : Read(project, "ManifestPath").LastOrDefault(path => !path.Contains("$("));
        var manifest = Path.GetFullPath(Path.Combine(folder, (named ?? "manifest.json").Replace('\\', '/')));
        return File.Exists(manifest) ? new AppModel(folder, manifest, project) : null;
    }

    private static string? FindProject(string folder) => Directory.EnumerateFiles(folder, "*.csproj").Order(StringComparer.Ordinal).FirstOrDefault();

    private static bool IsTopOfRepository(string folder) => Path.Exists(Path.Combine(folder, ".git"));

    private static string FindRoot(string folder)
    {
        if (Path.GetDirectoryName(folder) is { } source && Path.GetFileName(source) == "src")
            return Path.GetDirectoryName(source)!;
        for (var at = folder; at != null; at = Path.GetDirectoryName(at))
        {
            if (IsTopOfRepository(at))
                return at;
        }

        return folder;
    }

    /// <returns>The values that stand in the project for a property, in their order.</returns>
    private static string[] Read(string project, string property)
    {
        try
        {
            return [.. XDocument.Load(project).Descendants().Where(element => element.Name.LocalName == property).Select(element => element.Value.Trim()).Where(value => value.Length > 0)];
        }
        catch (XmlException exception)
        {
            throw new CalledWrongException($"{Path.GetFileName(project)} cannot be read: {exception.Message}", "Correct the project file.");
        }
    }

    private static async Task<string?> AskBuildAsync(string project, string property, CancellationToken cancellation)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet")
        {
            ArgumentList = { "msbuild", project, $"-getProperty:{property}", "-nologo" },
            WorkingDirectory = Path.GetDirectoryName(project),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var errors = process.StandardError.ReadToEndAsync(cancellation);
        var answer = (await process.StandardOutput.ReadToEndAsync(cancellation)).Trim();
        await process.WaitForExitAsync(cancellation);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"MSBuild could not tell {property} of {Path.GetFileName(project)}: {(await errors).Trim()} {answer}".Trim());
        return answer.Length == 0 ? null : answer;
    }

    /// <returns>The files of the manifest in the last commit, by name. Null when there is no commit with it.</returns>
    public IReadOnlyDictionary<string, string>? ReadLastCommit()
    {
        if (Repository.Discover(Folder) is not { } found)
            return null;

        using var repository = new Repository(found);
        var folder = Path.GetRelativePath(FollowLinks(repository.Info.WorkingDirectory), FollowLinks(Path.GetDirectoryName(Manifest)!)).Replace('\\', '/');
        var tree = folder == "." ? repository.Head.Tip?.Tree : repository.Head.Tip?[folder]?.Target as Tree;
        var files = tree?.Where(entry => entry.TargetType == TreeEntryTargetType.Blob && IsManifest(entry.Name))
            .ToDictionary(entry => entry.Name, entry => ((Blob)entry.Target).GetContentText());
        return files?.ContainsKey(Path.GetFileName(Manifest)) == true ? files : null;
    }

    /// <summary>The same files as <see cref="EAVFW.Extensions.Manifest.ManifestEnricherTool.ManifestMerger.GetManifestFiles"/> takes from a folder.</summary>
    private bool IsManifest(string name) => name == Path.GetFileName(Manifest) ||
        name.StartsWith("manifest.", StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.Ordinal) && name != "manifest.schema.json";

    /// <summary>Git gives the real path, and the folder one stands in can be a link.</summary>
    private static string FollowLinks(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var parent = Path.GetDirectoryName(full);
        if (parent == null)
            return full;

        var followed = Path.Combine(FollowLinks(parent), Path.GetFileName(full));
        return new DirectoryInfo(followed).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? followed;
    }
}
