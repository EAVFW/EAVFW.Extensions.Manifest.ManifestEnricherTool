using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

/// <summary>
/// Every rule has a manifest that breaks it and one that does not: they are the example <c>--explain</c> shows. A new rule is tested here
/// without anybody adding it.
/// </summary>
[TestClass]
public class LintRuleTests
{
    /// <summary>What must happen before the file of an example is written, for rules about git and about time.</summary>
    private static readonly Dictionary<string, Action<LintProject, string>> Before = new()
    {
        ["kept-version-edited"] = (project, right) =>
        {
            Repository.Init(project.Root);
            using var repository = new Repository(project.Root);
            project.Write("src/Crm.Models/manifests/manifest.1.0.0.g.json", right);
            LibGit2Sharp.Commands.Stage(repository, "*");
            var author = new Signature("Test", "test@example.test", DateTimeOffset.UnixEpoch);
            repository.Commit("A version", author, author);
        },
        ["manifest-part-not-built"] = (project, right) =>
            project.Write("src/Crm.Models/obj/manifest.g.json", "{}"),
    };

    public static IEnumerable<object[]> Codes => Linter.Rules.Select(rule => new object[] { rule.Code });

    [TestMethod]
    [DynamicData(nameof(Codes))]
    public void TheWrongExampleBreaksThisRuleAndNoOther(string code)
    {
        var rule = Find(code);
        using var project = LintProject.From(rule.Example, isRight: false);
        Prepare(project, rule, rule.Example.Wrong, TimeSpan.FromHours(-1));

        var findings = project.Lint().Findings;

        Assert.AreEqual(code, string.Join(", ", findings.Select(finding => finding.Code).Distinct()), Describe(findings));
        foreach (var finding in findings)
        {
            Assert.IsTrue(finding.Severity <= rule.Severity);
            Assert.IsTrue(File.Exists(finding.Position.File), finding.Position.File);
            Assert.IsTrue(finding.Message.EndsWith('.'), finding.Message);
            Assert.IsTrue(finding.Fix.EndsWith('.') || finding.Fix.EndsWith('}'), finding.Fix);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Codes))]
    public void TheRightExampleBreaksNoRule(string code)
    {
        var rule = Find(code);
        using var project = LintProject.From(rule.Example, isRight: true);
        Prepare(project, rule, rule.Example.Right, TimeSpan.FromHours(1));

        var findings = project.Lint().Findings;

        Assert.AreEqual(0, findings.Count, Describe(findings));
    }

    [TestMethod]
    [DynamicData(nameof(Codes))]
    public void TheRuleIsExplained(string code)
    {
        var rule = Find(code);

        StringAssert.Matches(code, new System.Text.RegularExpressions.Regex("^[a-z]+(-[a-z]+)+$"));
        Assert.IsTrue(rule.Title.Length is > 10 and < 80, rule.Title);
        Assert.IsTrue(rule.Explanation.Length > 80, rule.Explanation);
        var text = LintExplanation.Write(rule);
        StringAssert.Contains(text, "Wrong");
        StringAssert.Contains(text, "Right");
    }

    [TestMethod]
    public void NoTwoRulesHaveTheSameCode() =>
        CollectionAssert.AllItemsAreUnique(Linter.Rules.Select(rule => rule.Code).ToArray());

    private static LintRule Find(string code) => Linter.Rules.Single(rule => rule.Code == code);

    private static void Prepare(LintProject project, LintRule rule, string shown, TimeSpan builtAt)
    {
        if (!Before.TryGetValue(rule.Code, out var prepare))
            return;

        prepare(project, rule.Example.Right);
        project.Write(rule.Example.File, shown);
        var built = Path.Combine(project.Models, "obj", "manifest.g.json");
        if (File.Exists(built))
            File.SetLastWriteTimeUtc(built, DateTime.UtcNow + builtAt);
    }

    private static string Describe(IEnumerable<LintFinding> findings) =>
        string.Join("\n", findings.Select(finding => $"{finding.Position.Line}:{finding.Position.Column} {finding.Code} {finding.Text} Fix: {finding.Fix}"));
}
