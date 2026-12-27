using LibGit2Sharp;

namespace EAVFW.Cli.Skill;

/// <summary>What must be done with one file to make a folder the same as the skill. A new file has no content on the disk yet.</summary>
/// <param name="File">The whole path.</param>
/// <param name="Content">What to write, or null to remove the file.</param>
internal sealed record SkillChange(string File, SkillChangeKind Kind, byte[]? Content)
{
    /// <summary>True when the file has something that is not in the last commit, so that nobody could get it back.</summary>
    public bool WouldLoseWork { get; init; }
}

internal enum SkillChangeKind
{
    New,
    Replaced,
    Removed,
}

/// <summary>One folder of an app that the skill is written to.</summary>
internal static class SkillFolder
{
    private const int MostLinks = 40;

    /// <returns>What is different, and nothing when the folder has the skill as it is here.</returns>
    public static IReadOnlyList<SkillChange> Compare(string folder, IReadOnlyDictionary<string, byte[]> skill)
    {
        var changes = new List<SkillChange>();
        var there = Directory.Exists(folder) ? FindFiles(folder).ToHashSet(StringComparer.Ordinal) : [];

        foreach (var (name, content) in skill)
        {
            var file = Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));
            if (!there.Remove(file))
                changes.Add(new SkillChange(file, SkillChangeKind.New, content));
            else if (IsLink(file) || !SkillFiles.AreSame(File.ReadAllBytes(file), content))
                changes.Add(new SkillChange(file, SkillChangeKind.Replaced, content));
        }

        changes.AddRange(there.Order(StringComparer.Ordinal).Select(file => new SkillChange(file, SkillChangeKind.Removed, null)));

        if (changes.All(change => change.Kind == SkillChangeKind.New))
            return changes;

        var repositoryPath = Repository.Discover(folder);
        using var repository = repositoryPath == null ? null : new Repository(repositoryPath);
        return [.. changes.Select(change => change with { WouldLoseWork = change.Kind != SkillChangeKind.New && !IsInLastCommit(repository, change.File) })];
    }

    public static void Write(string folder, IEnumerable<SkillChange> changes)
    {
        // First what goes, so that a file can take the place of a folder.
        foreach (var change in changes.Where(change => change.Kind != SkillChangeKind.New).ToArray())
        {
            File.Delete(change.File);
            RemoveEmptyFolders(folder, Path.GetDirectoryName(change.File)!);
        }

        foreach (var change in changes.Where(change => change.Content != null))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(change.File)!);
            File.WriteAllBytes(change.File, change.Content!);
        }
    }

    /// <summary>The path with every link in it followed, so that two folders that are the same one are seen as one.</summary>
    public static string FollowLinks(string path) => FollowLinks(path, 0);

    private static string FollowLinks(string path, int followedLinks)
    {
        if (followedLinks > MostLinks)
            throw new IOException($"The links in {path} go in a circle.");

        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var followed = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var parent = followed;
            followed = Path.Combine(parent, part);
            if (new DirectoryInfo(followed).LinkTarget is { } target)
                followed = FollowLinks(Path.Combine(parent, target), followedLinks + 1);
        }

        return followed;
    }

    /// <summary>All files. A link to a folder counts as a file: what it leads to is not part of the skill.</summary>
    private static IEnumerable<string> FindFiles(string folder) =>
        new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 })
            .SelectMany(entry => entry is DirectoryInfo && entry.LinkTarget == null ? FindFiles(entry.FullName) : [entry.FullName]);

    private static bool IsLink(string file) => new FileInfo(file).LinkTarget != null;

    private static bool IsInLastCommit(Repository? repository, string file) =>
        repository?.Info.WorkingDirectory is { } root
        && repository.RetrieveStatus(Path.GetRelativePath(FollowLinks(root), file).Replace('\\', '/')) == FileStatus.Unaltered;

    private static void RemoveEmptyFolders(string top, string folder)
    {
        while (folder.Length > top.Length && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
            folder = Path.GetDirectoryName(folder)!;
        }
    }
}
