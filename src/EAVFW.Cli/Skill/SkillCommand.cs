using System.CommandLine;
using System.CommandLine.Parsing;
using EAVFW.Cli.Commands;
using EAVFW.Cli.Output;
using LibGit2Sharp;

namespace EAVFW.Cli.Skill;

/// <summary>Writes the skill <c>eavfw</c> to an app, for Claude Code and for the agents that read <c>.agents</c>.</summary>
public sealed class SkillCommand : ReportingCommand
{
    private static readonly string[] Folders = [".claude/skills/eavfw", ".agents/skills/eavfw"];

    private readonly Option<bool> _check = new("--check", "Write nothing, and return 1 when the skill in the app is another one than this tool has");

    private readonly Option<string?> _folder = new("--folder", "The folder of the app. Without it, the app that the current folder is in");

    public SkillCommand() : base("skill", "Write the skill eavfw to the app, for coding agents. It stops before it would lose work that is not in Git")
    {
        Add(_check);
        Add(_folder);
    }

    protected override Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation) =>
        Task.FromResult(Run(FindApp(arguments.GetValueForOption(_folder)), arguments.GetValueForOption(_check), SkillFiles.Read()));

    internal static CommandReport Run(string app, bool check, IReadOnlyDictionary<string, byte[]> skill)
    {
        app = SkillFolder.FollowLinks(app);

        // One of the folders is often a link to the other.
        var folders = Folders.Select(folder => SkillFolder.FollowLinks(Path.Combine(app, folder))).Distinct(StringComparer.Ordinal).ToArray();
        if (folders.FirstOrDefault(folder => Name(app, folder).StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(Name(app, folder))) is { } outside)
        {
            return new CommandReport
            {
                Command = "skill",
                Summary = $"Not written: the folder of the skill is a link that leads out of the app, to {outside}.",
                Next = ["Replace the link with a folder, and run \"dotnet eavfw skill\" again."],
                ExitCode = ExitCodes.Correct,
            };
        }

        var changes = folders.Select(folder => (Folder: folder, Files: SkillFolder.Compare(folder, skill))).ToArray();
        var all = changes.SelectMany(change => change.Files).ToArray();

        if (all.Length == 0)
            return new SkillReport { Command = "skill", Summary = $"The skill eavfw is the one of this tool, version {Program.Version}." };

        if (check)
        {
            return new CommandReport
            {
                Command = "skill",
                Summary = $"The skill eavfw is not the one of this tool, version {Program.Version}.",
                Findings = [.. changes.SelectMany(change => Directory.Exists(change.Folder)
                    ? change.Files.Select(file => Finding("skill-differs", Name(app, file.File), Difference(file.Kind)))
                    : [Finding("skill-differs", Name(app, change.Folder), "the folder is not there.")])],
                Next = ["Run \"dotnet eavfw skill\"."],
                ExitCode = ExitCodes.Correct,
            };
        }

        var lost = all.Where(change => change.WouldLoseWork).ToArray();
        if (lost.Length > 0)
        {
            return new CommandReport
            {
                Command = "skill",
                Summary = $"Not written: {Count(lost.Length, "file")} would lose something that is not in Git.",
                Findings = [.. lost.Select(change => Finding(
                    "not-in-git",
                    Name(app, change.File),
                    change.Kind == SkillChangeKind.Removed ? "this file is not part of the skill, and would be removed." : "this file is different from the skill, and would be replaced.",
                    "Move what you want to keep to a skill of your own, or commit the file."))],
                Next = ["Ask the user what to do with these files. Then run \"dotnet eavfw skill\" again."],
                ExitCode = ExitCodes.Correct,
            };
        }

        foreach (var (folder, files) in changes)
            SkillFolder.Write(folder, files);

        string[] Of(params SkillChangeKind[] kinds) => [.. all.Where(change => kinds.Contains(change.Kind)).Select(change => Name(app, change.File))];
        var replaced = Of(SkillChangeKind.Replaced);
        var removed = Of(SkillChangeKind.Removed);
        var added = Of(SkillChangeKind.New);

        // There are many, and nothing was lost by them. Their names are in the JSON.
        IEnumerable<string> AddedIn() => changes
            .Select(change => (change.Folder, New: change.Files.Count(file => file.Kind == SkillChangeKind.New)))
            .Where(change => change.New > 0)
            .Select(change => $"  + {Name(app, change.Folder)}: {Count(change.New, "new file")}\n");

        return new SkillReport
        {
            Command = "skill",
            Summary = $"Wrote the skill eavfw, version {Program.Version}: {added.Length} new, {replaced.Length} replaced, {removed.Length} removed.",
            Written = Of(SkillChangeKind.New, SkillChangeKind.Replaced),
            Replaced = replaced,
            Removed = removed,
            Details = string.Concat([.. replaced.Select(file => $"  ~ {file}\n"), .. removed.Select(file => $"  - {file}\n"), .. AddedIn()]),
            Next = replaced.Length + removed.Length > 0
                ? [
                    $"See what changed: git diff -- {string.Join(' ', folders.Select(folder => Name(app, folder)))}",
                    "If somebody had written rules of your own in these files, the last commit still has them. Put them in a skill of your own.",
                    "Commit the skill.",
                ]
                : ["Commit the skill."],
        };
    }

    /// <summary>The folder that was named, or the nearest one at or above the current folder that has a model. It does not go out of the Git repository.</summary>
    internal static string FindApp(string? named)
    {
        if (named != null)
        {
            return Directory.Exists(named)
                ? Path.GetFullPath(named)
                : throw new CalledWrongException($"There is no folder '{named}'.", "Give the folder of the app: dotnet eavfw skill --folder <app>");
        }

        var current = SkillFolder.FollowLinks(Directory.GetCurrentDirectory());
        var top = Repository.Discover(current) is { } git && GetWorkingDirectory(git) is { } root ? SkillFolder.FollowLinks(root) : null;
        for (var folder = current; folder != null; folder = Path.GetDirectoryName(folder))
        {
            var source = Path.Combine(folder, "src");
            if (Directory.Exists(source) && Directory.EnumerateDirectories(source).Any(project => File.Exists(Path.Combine(project, "manifest.json"))))
                return folder;
            if (folder == top)
                break;
        }

        try
        {
            // The project can name another file than manifest.json.
            return AppModel.Find(null).Root;
        }
        catch (CalledWrongException)
        {
            throw new CalledWrongException("There is no app here: no model in this folder, and none in src/*/ of a folder above it.", "Go to the folder of the app, or name it: dotnet eavfw skill --folder <app>");
        }
    }

    private static string? GetWorkingDirectory(string git)
    {
        using var repository = new Repository(git);
        return repository.Info.WorkingDirectory;
    }

    private static ReportFinding Finding(string code, string file, string message, string? fix = null) =>
        new(code, "error", file, null, null, null, message, fix);

    private static string Difference(SkillChangeKind kind) => kind switch
    {
        SkillChangeKind.New => "this file is missing.",
        SkillChangeKind.Replaced => "this file is different.",
        _ => "this file is not part of the skill.",
    };

    private static string Name(string app, string file) => Path.GetRelativePath(app, file).Replace('\\', '/');

    private static string Count(int number, string what) => number == 1 ? $"1 {what}" : $"{number} {what}s";
}
