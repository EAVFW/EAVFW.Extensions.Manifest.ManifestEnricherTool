using System.Text.Json;
using EAVFW.Cli.Commands;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

[TestClass]
public class LintAndShowTests
{
    [TestMethod]
    public async Task Show_and_lint_leave_every_file_as_it_was()
    {
        using var app = new TestApp();
        await app.StartAsync();
        app.Edit("\"City\": {}", "\"Citty\": {}");
        var before = app.Picture();

        await app.SucceedAsync("show");
        await app.SucceedAsync("show", "Company");
        await app.SucceedAsync("lint");

        Assert.AreEqual(before, app.Picture());
    }

    [TestMethod]
    public async Task Show_works_before_anything_is_generated()
    {
        using var app = new TestApp();

        TestApp.AssertExpected("show.json", await app.SucceedAsync("show", "--json"));
        TestApp.AssertExpected("show-company.json", await app.SucceedAsync("show", "Company", "--json"));
        TestApp.AssertExpected("show.txt", await app.SucceedAsync("show") + "----------\n" + await app.SucceedAsync("show", "contact"));
        Assert.IsFalse(app.Has("obj/manifest.g.json"));
    }

    [TestMethod]
    public async Task Show_has_the_numbers_of_a_choice()
    {
        using var app = new TestApp();
        app.Edit("\"City\": { \"type\": \"string\" }", "\"Kind\": { \"type\": { \"type\": \"choice\", \"name\": \"Company Kind\", \"options\": { \"Customer\": 1, \"Supplier\": { \"value\": 2 } } } }");
        app.Edit(", \"City\": {}", "");

        StringAssert.Contains(await app.SucceedAsync("show", "Company"), "choice: 1 Customer, 2 Supplier");
    }

    [TestMethod]
    public async Task Show_guesses_what_a_wrong_name_means()
    {
        using var app = new TestApp();

        var (code, answer, _) = await app.RunAsync("show", "Compani");

        Assert.AreEqual(2, code);
        StringAssert.Contains(answer, "Did you mean 'Company'?");
    }

    [TestMethod]
    public async Task Lint_has_the_place_of_a_mistake()
    {
        using var app = new TestApp();
        app.Edit("\"referenceType\": \"Company\"", "\"referenceType\": \"Compani\"");

        var (code, answer, _) = await app.RunAsync("lint", "--json");

        TestApp.AssertExpected("lint-missing-entity.json", answer);
        Assert.AreEqual(1, code);
    }

    [TestMethod]
    public async Task Lint_sees_that_the_database_has_the_version()
    {
        using var app = new TestApp();
        await app.StartAsync();
        app.Edit("\"City\": { \"type\": \"string\" }", "\"City\": { \"type\": \"string\" }, \"Phone\": { \"type\": \"string\" }");

        var (code, answer, _) = await app.RunAsync("lint");

        Assert.AreEqual(1, code);
        StringAssert.Contains(answer, "The local database already has version 1.0.0, so it will not get this change. [version-in-use]");
    }

    [TestMethod]
    public async Task Lint_compares_with_a_commit_that_is_there()
    {
        using var app = new TestApp();
        app.Commit();

        Assert.AreEqual(0, (await app.RunAsync("lint", "--since", "HEAD")).Code);
        Assert.AreEqual(2, (await app.RunAsync("lint", "--since", "origin/nowhere")).Code);
        Assert.AreEqual(2, (await app.RunAsync("lint", "--since", "a b..")).Code);
    }

    [TestMethod]
    public async Task Every_rule_can_be_explained()
    {
        using var all = JsonDocument.Parse((await Cli.RunAsync("lint", "--explain", "all", "--json")).Out);
        Assert.AreEqual(Linter.Rules.Count, all.RootElement.GetProperty("rules").GetArrayLength());

        foreach (var code in Linter.Rules.Select(rule => rule.Code).Append(ModelCheck.VersionInUse).Append(ModelCheck.CannotGenerate).Append(ModelCheck.ToolVersionsDiffer))
        {
            var (exit, answer, _) = await Cli.RunAsync("lint", "--explain", code);
            Assert.AreEqual(0, exit, code);

            // The one place that shows it is what stands in the package.json of an app.
            Assert.IsFalse(answer.Replace("dotnet tool run eavfw-manifest sql", "").Contains("eavfw-manifest"), answer);
            Assert.IsFalse(answer.Contains("npm run gm"), answer);
        }

        Assert.AreEqual(2, (await Cli.RunAsync("lint", "--explain", "nothing-like-it")).Code);
    }

    /// <summary>The linter is shared with a tool that has other commands.</summary>
    [TestMethod]
    public async Task No_finding_names_the_other_tool()
    {
        // The program sets the names when it starts.
        await Cli.RunAsync("--version");

        foreach (var rule in Linter.Rules)
        {
            var example = rule.Example;
            var root = Directory.CreateTempSubdirectory("eavfw-rule-").FullName;
            try
            {
                var model = Path.Combine(root, "src", "Crm.Models");
                Directory.CreateDirectory(Path.Combine(model, "manifests"));
                Directory.CreateDirectory(Path.Combine(root, ".git"));
                File.WriteAllText(Path.Combine(model, "manifest.json"), example.File == null ? example.Wrong : """{ "version": "1.0.0", "entities": {} }""");
                if (example.Kept != null)
                    File.WriteAllText(Path.Combine(model, "manifests", "manifest.1.0.0.g.json"), example.Kept);
                if (example.Settings != null)
                    File.WriteAllText(Path.Combine(model, LintSettings.FileName), example.Settings);
                foreach (var (name, text) in (example.Others ?? new Dictionary<string, string>()).Append(new(example.File ?? "none", example.Wrong)))
                {
                    var file = Path.Combine(root, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    File.WriteAllText(file, text);
                }

                var said = string.Concat(Linter.Run(model).Findings.Select(finding => $"{finding.Text} {finding.Fix}\n"));
                Assert.IsFalse(said.Contains("eavfw-manifest") || said.Contains("npm run gm"), said);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
