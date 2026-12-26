using System.Text;
using System.Text.Json;
using EAVFW.Cli.Output;
using EAVFW.Cli.Skill;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Skill;

[TestClass]
public class SkillCommandTests
{
    private const string Claude = ".claude/skills/eavfw";
    private const string Agents = ".agents/skills/eavfw";

    private static readonly IReadOnlyDictionary<string, byte[]> First = Skill(("SKILL.md", "one\ntwo\n"), ("references/old.md", "old\n"));
    private static readonly IReadOnlyDictionary<string, byte[]> Second = Skill(("SKILL.md", "one\nthree\n"), ("prompts/new.md", "new\n"));

    private string _app = "";

    [TestInitialize]
    public void MakeApp()
    {
        _app = Directory.CreateTempSubdirectory("eavfw-skill-").FullName;
        Repository.Init(_app);
        Write("src/Crm.Models/manifest.json", "{}");
        Commit();
    }

    [TestCleanup]
    public void RemoveApp()
    {
        // Git makes its files read-only, and Windows does not remove those.
        foreach (var file in new DirectoryInfo(_app).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            file.Attributes = FileAttributes.Normal;
        Directory.Delete(_app, recursive: true);
    }

    [TestMethod]
    public void The_skill_is_written_to_both_folders()
    {
        var report = Run(First);

        Assert.IsTrue(report.Ok);
        CollectionAssert.AreEquivalent(new[] { $"{Claude}/SKILL.md", $"{Claude}/references/old.md", $"{Agents}/SKILL.md", $"{Agents}/references/old.md" }, report.Written.ToArray());
        Assert.AreEqual("one\ntwo\n", Read($"{Claude}/SKILL.md"));
        Assert.AreEqual("old\n", Read($"{Agents}/references/old.md"));
        Assert.IsTrue(Run(First, check: true).Ok);
    }

    [TestMethod]
    public void The_same_skill_again_writes_nothing()
    {
        Run(First);

        var report = Run(First);

        Assert.IsTrue(report.Ok);
        Assert.AreEqual(0, report.Written.Count);
    }

    [TestMethod]
    public void A_newer_skill_takes_the_place_of_a_committed_one_and_says_so()
    {
        Run(First);
        Commit();

        var report = (SkillReport)Run(Second);

        Assert.IsTrue(report.Ok, report.Summary);
        Assert.AreEqual("one\nthree\n", Read($"{Claude}/SKILL.md"));
        Assert.IsFalse(Directory.Exists(Path.Combine(_app, Claude, "references")));
        CollectionAssert.AreEquivalent(new[] { $"{Claude}/SKILL.md", $"{Agents}/SKILL.md" }, report.Replaced.ToArray());
        CollectionAssert.AreEquivalent(new[] { $"{Claude}/references/old.md", $"{Agents}/references/old.md" }, report.Removed.ToArray());

        using var json = JsonDocument.Parse(report.ToJson());
        Assert.AreEqual(2, json.RootElement.GetProperty("replaced").GetArrayLength());
        Assert.AreEqual(2, json.RootElement.GetProperty("removed").GetArrayLength());
        StringAssert.Contains(ReportText.Write(report), $"~ {Claude}/SKILL.md");
        StringAssert.Contains(ReportText.Write(report), $"- {Claude}/references/old.md");
        StringAssert.Contains(ReportText.Write(report), $"+ {Claude}: 1 new file\n");
    }

    [TestMethod]
    public void It_stops_at_an_edit_that_is_not_committed()
    {
        Run(First);
        Commit();
        Write($"{Agents}/SKILL.md", "mine\n");

        AssertStops(Second, $"{Agents}/SKILL.md");
    }

    [TestMethod]
    public void It_stops_at_an_edit_that_is_only_staged()
    {
        Run(First);
        Commit();
        Write($"{Claude}/SKILL.md", "mine\n");
        using (var repository = new Repository(_app))
            LibGit2Sharp.Commands.Stage(repository, "*");

        AssertStops(Second, $"{Claude}/SKILL.md");
    }

    [TestMethod]
    public void It_stops_at_a_file_of_the_user_that_is_not_in_Git()
    {
        Run(First);
        Commit();
        Write($"{Claude}/references/mine.md", "mine\n");

        AssertStops(First, $"{Claude}/references/mine.md");
        AssertStops(Second, $"{Claude}/references/mine.md");
    }

    [TestMethod]
    public void It_stops_at_a_file_that_Git_ignores()
    {
        Write(".gitignore", "mine.md\n");
        Run(First);
        Commit();
        Write($"{Claude}/mine.md", "mine\n");

        AssertStops(First, $"{Claude}/mine.md");
    }

    [TestMethod]
    public void It_stops_without_a_repository()
    {
        var app = Directory.CreateTempSubdirectory("eavfw-skill-").FullName;
        try
        {
            Assert.IsTrue(SkillCommand.Run(app, false, First).Ok);

            var report = SkillCommand.Run(app, false, Second);

            Assert.AreEqual(1, report.ExitCode);
            Assert.AreEqual(4, report.Findings.Count);
            Assert.AreEqual("one\ntwo\n", File.ReadAllText(Path.Combine(app, Claude, "SKILL.md")));
        }
        finally
        {
            Directory.Delete(app, recursive: true);
        }
    }

    [TestMethod]
    public void Other_line_ends_are_no_difference()
    {
        Run(First);
        Write($"{Claude}/SKILL.md", "one\r\ntwo\r\n");

        Assert.IsTrue(Run(First, check: true).Ok);
        Assert.AreEqual(0, Run(First).Written.Count);
    }

    [TestMethod]
    public void Another_skill_is_never_touched()
    {
        Write(".claude/skills/eavfw-own/SKILL.md", "mine\n");
        Write(".agents/skills/other/SKILL.md", "mine\n");

        Assert.IsTrue(Run(First).Ok);

        Assert.AreEqual("mine\n", Read(".claude/skills/eavfw-own/SKILL.md"));
        Assert.AreEqual("mine\n", Read(".agents/skills/other/SKILL.md"));
    }

    [TestMethod]
    public void The_check_names_the_files_and_writes_nothing()
    {
        Run(First);
        Directory.Delete(Path.Combine(_app, ".agents"), recursive: true);

        var report = Run(Second, check: true);

        Assert.AreEqual(1, report.ExitCode);
        CollectionAssert.AreEquivalent(
            new[] { $"{Claude}/SKILL.md", $"{Claude}/prompts/new.md", $"{Claude}/references/old.md", Agents },
            report.Findings.Select(finding => finding.File).ToArray());
        Assert.AreEqual("one\ntwo\n", Read($"{Claude}/SKILL.md"));
        Assert.IsFalse(Directory.Exists(Path.Combine(_app, ".agents")));
    }

    [TestMethod]
    public void Two_folders_that_are_one_are_written_once()
    {
        if (OperatingSystem.IsWindows())
            return; // Making a link asks for more rights there.

        Directory.CreateDirectory(Path.Combine(_app, ".agents"));
        Directory.CreateDirectory(Path.Combine(_app, ".claude/skills"));
        Directory.CreateSymbolicLink(Path.Combine(_app, ".agents/skills"), "../.claude/skills");
        Assert.AreEqual(2, Run(First).Written.Count);
        Commit();

        var report = Run(Second);

        Assert.IsTrue(report.Ok, report.Summary);
        Assert.AreEqual("one\nthree\n", Read($"{Agents}/SKILL.md"));
    }

    [TestMethod]
    public void A_folder_outside_the_app_is_not_written()
    {
        if (OperatingSystem.IsWindows())
            return; // Making a link asks for more rights there.

        var outside = Directory.CreateTempSubdirectory("eavfw-skill-").FullName;
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_app, ".claude"), outside);

            Assert.AreEqual(1, Run(First).ExitCode);
            Assert.IsFalse(Directory.EnumerateFileSystemEntries(outside).Any());
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [TestMethod]
    public void What_a_link_in_the_folder_leads_to_is_kept()
    {
        if (OperatingSystem.IsWindows())
            return; // Making a link asks for more rights there.

        Write("docs/rules.md", "mine\n");
        Run(First);
        Directory.CreateSymbolicLink(Path.Combine(_app, Claude, "rules"), "../../../docs");
        Commit();

        var report = Run(First);

        Assert.IsTrue(report.Ok, report.Summary);
        Assert.IsFalse(Directory.Exists(Path.Combine(_app, Claude, "rules")));
        Assert.AreEqual("mine\n", Read("docs/rules.md"));
    }

    [TestMethod]
    public async Task The_command_writes_the_skill_that_is_packed()
    {
        var (code, answer, _) = await Cli.RunAsync("skill", "--folder", _app, "--json");
        Assert.AreEqual(0, code, answer);
        using var json = JsonDocument.Parse(answer);
        Assert.IsTrue(json.RootElement.GetProperty("ok").GetBoolean());
        foreach (var (name, content) in SkillFiles.Read())
        {
            Assert.IsTrue(File.ReadAllBytes(Path.Combine(_app, Claude, name)).AsSpan().SequenceEqual(content), name);
            Assert.IsFalse(content.Contains((byte)'\r'), name);
        }

        (code, answer, _) = await Cli.RunAsync("skill", "--folder", _app, "--check");
        Assert.AreEqual(0, code, answer);
    }

    [TestMethod]
    public async Task A_folder_that_is_not_there_is_a_wrong_call()
    {
        var (code, answer, _) = await Cli.RunAsync("skill", "--folder", Path.Combine(_app, "nowhere"));

        Assert.AreEqual(2, code, answer);
        Assert.IsFalse(Directory.Exists(Path.Combine(_app, "nowhere")));
    }

    private void AssertStops(IReadOnlyDictionary<string, byte[]> skill, params string[] files)
    {
        var before = Snapshot();

        var report = Run(skill);

        Assert.AreEqual(1, report.ExitCode, report.Summary);
        CollectionAssert.AreEquivalent(files, report.Findings.Select(finding => finding.File).ToArray());
        Assert.AreEqual(before, Snapshot());
    }

    private string Snapshot() =>
        string.Join('\n', new[] { Claude, Agents }.SelectMany(folder => Directory.GetFiles(Path.Combine(_app, folder), "*", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal).Select(file => $"{file}: {File.ReadAllText(file)}"));

    private CommandReport Run(IReadOnlyDictionary<string, byte[]> skill, bool check = false) => SkillCommand.Run(_app, check, skill);

    private string Read(string file) => File.ReadAllText(Path.Combine(_app, file));

    private void Write(string file, string text)
    {
        var path = Path.Combine(_app, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private void Commit()
    {
        using var repository = new Repository(_app);
        LibGit2Sharp.Commands.Stage(repository, "*");
        var author = new Signature("Test", "test@example.test", DateTimeOffset.Now);
        repository.Commit("test", author, author, new CommitOptions { AllowEmptyCommit = true });
    }

    private static Dictionary<string, byte[]> Skill(params (string Name, string Text)[] files) =>
        files.ToDictionary(file => file.Name, file => Encoding.UTF8.GetBytes(file.Text));
}
