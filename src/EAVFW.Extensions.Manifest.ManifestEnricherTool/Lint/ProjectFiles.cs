using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>Something found in a text file.</summary>
/// <param name="File">The file, from the folder of the project.</param>
public sealed record TextMatch(string File, SourcePosition Position, Match Match);

/// <summary>A file of the project that is not a manifest.</summary>
public sealed class ProjectFile(string root, string file)
{
    private string _text;

    private string Text => _text ??= File.ReadAllText(file);

    private string Name => Path.GetRelativePath(root, file).Replace('\\', '/');

    /// <summary>Empty when it cannot be read, as other tools tell that better.</summary>
    public ManifestNode Json => ManifestReader.Parse(file, Text).Root ?? new ManifestNode { Kind = ManifestNodeKind.Object };

    /// <summary>What stands in a comment is left out.</summary>
    public IEnumerable<TextMatch> Find(Regex pattern)
    {
        var text = WithoutComments(Text);
        foreach (Match match in pattern.Matches(text))
        {
            var before = text[..match.Index];
            yield return new TextMatch(Name, new SourcePosition(file, before.Count(sign => sign == '\n') + 1, match.Index - before.LastIndexOf('\n')), match);
        }
    }

    /// <summary>Puts blanks for comments, so that everything else keeps its place.</summary>
    private static string WithoutComments(string text) =>
        Regex.Replace(text, @"(?<!:)//[^\n]*|/\*.*?\*/|<!--.*?-->", comment => Regex.Replace(comment.Value, @"[^\n]", " "), RegexOptions.Singleline);
}

/// <summary>The files around the manifest that some rules look at.</summary>
public sealed class ProjectFiles
{
    private static readonly string[] LeftOut = ["node_modules", "bin", "obj", "artifacts", "external", "Generated", "wwwroot"];

    /// <summary>How far above the manifest the top can be. Further up it is another, larger thing, which takes long to look through.</summary>
    private const int HighestTop = 3;

    private const int DeepestFolder = 4;

    private const int MostFolders = 300;

    private readonly string _root;
    private readonly string[] _files;

    /// <param name="folder">The folder of the manifest. The project is the nearest folder above it that looks like the top of one.</param>
    public ProjectFiles(string folder)
    {
        var at = new DirectoryInfo(Path.GetFullPath(folder));
        for (var step = 0; at != null && _root == null && step <= HighestTop; step++, at = at.Parent)
        {
            if (IsTop(at.FullName))
                _root = at.FullName;
        }

        _files = _root == null ? [] : [.. GetFiles(_root).Order(StringComparer.Ordinal)];
    }

    /// <summary>Null when there is none.</summary>
    public ProjectFile PackageJson => FindAtTop("package.json");

    /// <summary>Null when there is none.</summary>
    public ProjectFile BuildProperties => FindAtTop("Directory.Build.props");

    public IEnumerable<ProjectFile> ProjectFilesOfDotNet => Select(file => file.EndsWith(".csproj"));

    public IEnumerable<ProjectFile> AppHostCode => Select(file => file.EndsWith(".cs") && IsInAppHost(file));

    /// <summary>What the AppHost reads its settings from.</summary>
    public IEnumerable<ProjectFile> AppHostSettings => Select(file =>
        IsInAppHost(file) && Regex.IsMatch(Path.GetFileName(file), @"^(appsettings.*|launchSettings)\.json$"));

    private static bool IsTop(string folder) =>
        Directory.Exists(Path.Combine(folder, ".git")) ||
        File.Exists(Path.Combine(folder, ".git")) ||
        File.Exists(Path.Combine(folder, "package.json")) ||
        File.Exists(Path.Combine(folder, "Directory.Build.props")) ||
        Directory.EnumerateFiles(folder, "*.sln*").Any();

    /// <summary>Goes through the nearest folders first, and stops where a project would be unusually large.</summary>
    private static List<string> GetFiles(string root)
    {
        var files = new List<string>();
        var folders = new Queue<(string Path, int Depth)>([(root, 0)]);
        for (var seen = 0; seen < MostFolders && folders.TryDequeue(out var folder); seen++)
        {
            files.AddRange(Directory.EnumerateFiles(folder.Path));
            if (folder.Depth == DeepestFolder)
                continue;

            foreach (var inner in Directory.EnumerateDirectories(folder.Path))
            {
                var name = Path.GetFileName(inner);
                if (!name.StartsWith('.') && !LeftOut.Contains(name))
                    folders.Enqueue((inner, folder.Depth + 1));
            }
        }

        return files;
    }

    private bool IsInAppHost(string file)
    {
        var folders = Path.GetRelativePath(_root, file).Split(Path.DirectorySeparatorChar).SkipLast(1);
        return folders.Any(folder => folder.EndsWith("AppHost", StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<ProjectFile> Select(Func<string, bool> isWanted) => _files.Where(isWanted).Select(file => new ProjectFile(_root, file));

    private ProjectFile FindAtTop(string name) => Select(file => file == Path.Combine(_root, name)).FirstOrDefault();
}
