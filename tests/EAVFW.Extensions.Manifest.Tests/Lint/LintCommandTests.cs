using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

[TestClass]
public class LintCommandTests
{
    /// <summary>One error in line 3 and one warning in line 4.</summary>
    private const string TwoMistakes = """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Phone": { "type": "phone" },
          "Total": {}
        } } } }
        """;

    private const string OneWarning = """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Total": {}
        } } } }
        """;

    [TestMethod]
    public async Task EveryMistakeIsToldWithItsPlaceAndWhatToDo()
    {
        using var project = new LintProject(TwoMistakes);

        var (code, text, _) = await project.Run();

        var file = Path.GetRelativePath(Directory.GetCurrentDirectory(), Path.Combine(project.Models, "manifest.json")).Replace('\\', '/');
        var lines = text.Split(Environment.NewLine);
        Assert.AreEqual(1, code);
        StringAssert.StartsWith(lines[0], $"{file}:3:22 error unknown-attribute-type entities/Order/attributes/Phone: there is no type 'phone'");
        StringAssert.StartsWith(lines[1], "  Fix: Write \"type\": { \"type\": \"string\", \"format\": \"phone\" }.");
        StringAssert.StartsWith(lines[2], $"{file}:4:3 warning attribute-without-type entities/Order/attributes/Total: ");
        StringAssert.Contains(text, "1 error, 1 warning.");
    }

    [TestMethod]
    public async Task WarningsStopOnlyWhenItIsStrict()
    {
        using var project = new LintProject(OneWarning);

        Assert.AreEqual(0, (await project.Run()).Code);
        Assert.AreEqual(1, (await project.Run("--strict")).Code);
    }

    [TestMethod]
    public async Task AManifestWithoutMistakesIsFineAlsoWhenItIsStrict()
    {
        using var project = new LintProject();

        var (code, text, _) = await project.Run("--strict");

        Assert.AreEqual(0, code);
        Assert.AreEqual("Nothing is wrong.", text.Trim());
    }

    [TestMethod]
    public async Task OtherProgramsGetJson()
    {
        using var project = new LintProject(TwoMistakes);

        var (code, text, _) = await project.Run("--format", "json");

        var result = JObject.Parse(text);
        Assert.AreEqual(1, code);
        Assert.AreEqual(1, result.Value<int>("errors"));
        var finding = result["findings"]![0]!;
        Assert.AreEqual("unknown-attribute-type", finding.Value<string>("code"));
        Assert.AreEqual("error", finding.Value<string>("severity"));
        Assert.AreEqual(3, finding.Value<int>("line"));
        Assert.AreEqual("entities/Order/attributes/Phone", finding.Value<string>("path"));
        StringAssert.StartsWith(finding.Value<string>("fix"), "Write ");
    }

    [TestMethod]
    public async Task GitHubGetsANoteForEachMistake()
    {
        using var project = new LintProject(TwoMistakes);
        Repository.Init(project.Root);

        var (_, text, _) = await project.Run("--format", "github");

        StringAssert.StartsWith(text, "::error file=src/Crm.Models/manifest.json,line=3,col=22,title=unknown-attribute-type::entities/Order/attributes/Phone: there is no type 'phone'");
        StringAssert.Contains(text, "%0AFix: Write ");
        StringAssert.Contains(text, "::warning file=src/Crm.Models/manifest.json,line=4,");
    }

    [TestMethod]
    [DataRow("""{ "version": "1.0.0" "entities": {} }""")]
    [DataRow("""{ "version": "1.0.0", """)]
    [DataRow("[]")]
    [DataRow("")]
    [DataRow("""{ "a": 1 } { "b": 2 }""")]
    public async Task ABrokenFileIsToldInOneLine(string manifest)
    {
        using var project = new LintProject(manifest);

        var (code, text, error) = await project.Run();

        Assert.AreEqual(1, code);
        Assert.AreEqual("", error);
        StringAssert.Contains(text, " error broken-json the file cannot be read as JSON");
        Assert.IsFalse(text.Contains("   at "), text);
    }

    [TestMethod]
    public async Task EveryBrokenFileIsTold()
    {
        using var project = new LintProject("{ ").Write("src/Crm.Models/manifest.sales.json", "{ \"entities\": ");

        var (_, text, _) = await project.Run();

        StringAssert.Contains(text, "2 errors");
        StringAssert.Contains(text, "manifest.sales.json:1:");
    }

    /// <summary>Whatever stands in the manifest, one gets findings and no trace.</summary>
    [TestMethod]
    [DataRow("""{ "variables": { "a": "[variables('a')]" }, "entities": "[variables('a')]" }""")]
    [DataRow("""{ "variables": { "a": { "x": "[variables('b')]" }, "b": { "y": "[variables('a')]" } }, "entities": { "Order": { "[merge()]": "[variables('a')]" } } }""")]
    [DataRow("""{ "variables": { "a": { "[merge()]": "[variables('b')]" }, "b": { "[merge()]": "[variables('a')]" } }, "entities": { "Order": { "attributes": { "[merge()]": "[variables('a')]" } } } }""")]
    [DataRow("""{ "variables": [], "entities": [] }""")]
    [DataRow("""{ "variables": 1, "apps": [], "entities": null }""")]
    [DataRow("""{ "version": 1, "entities": { "Order": "x", "Item": null, "Line": [] } }""")]
    [DataRow("""{ "entities": { "Order": { "TPT": 1, "pluralName": 1, "attributes": "x", "keys": 1, "views": [], "forms": "x", "sitemap": 1, "wizards": [] } } }""")]
    [DataRow("""{ "entities": { "Order": { "TPT": "Order", "pluralName": "", "keys": { "A": 1, "B": [1, {}] }, "attributes": { "": {}, "A": 5, "B": { "type": 5 }, "C": { "type": [] }, "D": { "type": { "type": {} } } } } } }""")]
    [DataRow("""{ "entities": { "Order": { "TPT": "Item", "attributes": {} }, "Item": { "TPT": "Order", "attributes": {} } } }""")]
    [DataRow("""{ "entities": { "Order": { "attributes": { "A": { "type": { "type": "choice", "name": 1, "options": [] } }, "B": { "type": { "type": "choice", "name": "X", "options": { "A": null, "B": {}, "C": "x" } } }, "C": { "type": { "type": "lookup", "referenceType": 1, "cascade": 1, "forms": { "Main": { "type": "Main" } } } } } } } }""")]
    [DataRow("""{ "entities": { "Order": { "attributes": { "A": {} }, "forms": { "F": 1, "G": { "type": 1, "layout": 1, "columns": [], "ribbon": { "a": 1, "b": {} }, "scripts": 1 } }, "views": { "V": { "filter": 1, "columns": { "A": 1, "B": { "roles": [], "sorted": 1 } }, "ribbon": 1 } } } } }""")]
    public async Task OddManifestsGiveNoTrace(string manifest)
    {
        using var project = new LintProject(manifest)
            .Write("src/Crm.Models/manifests/manifest.0.8.0.g.json", manifest)
            .Write("src/Crm.Models/manifests/manifest.0.9.0.g.json", """{ "version": "0.9.0" }""");

        var (_, text, error) = await project.Run();

        Assert.AreEqual("", error);
        Assert.IsFalse(text.Contains(Linter.RuleBroke), text.Replace('{', '('));
    }

    [TestMethod]
    public void APlaceInTheNavigationWithoutAnAppIsStillOnePlace()
    {
        using var project = new LintProject("""
            { "apps": { "CRM": {} }, "entities": { "Order": { "pluralName": "Orders",
              "sitemap": { "area": "Sales", "locale": { "1030": { "title": "Salg" } } },
              "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
            """);

        Assert.AreEqual("entities/Order/sitemap", project.Lint().Findings.Single().Path);
    }

    [TestMethod]
    public void AMistakeInAPartIsToldInThatFile()
    {
        using var project = new LintProject().Write("src/Crm.Models/manifest.sales.json", """
            { "entities": { "Order": { "attributes": {
              "Phone": { "type": "phone" }
            } } } }
            """);

        var finding = project.Lint().Findings.Single();

        Assert.AreEqual("manifest.sales.json", Path.GetFileName(finding.Position.File));
        Assert.AreEqual(2, finding.Position.Line);
    }

    [TestMethod]
    public void ARuleIsTurnedOffWithAReasonInOnePlace()
    {
        using var project = new LintProject(TwoMistakes).Write($"src/Crm.Models/{LintSettings.FileName}", """
            { "off": [ { "rule": "attribute-without-type", "where": "entities/Order/*", "reason": "It holds texts from an old system." } ] }
            """);

        var result = project.Lint();

        Assert.AreEqual("unknown-attribute-type", result.Findings.Single().Code);
        Assert.AreEqual(1, result.TurnedOff);
    }

    [TestMethod]
    public void ARuleIsOffOnlyWhereItSays()
    {
        using var project = new LintProject(TwoMistakes).Write($"src/Crm.Models/{LintSettings.FileName}", """
            { "off": [ { "rule": "attribute-without-type", "where": "entities/Customer/*", "reason": "It holds texts from an old system." } ] }
            """);

        Assert.AreEqual(2, project.Lint().Findings.Count);
    }

    [TestMethod]
    public void WithoutAReasonARuleStaysOn()
    {
        using var project = new LintProject(TwoMistakes).Write($"src/Crm.Models/{LintSettings.FileName}", """
            { "off": [ { "rule": "attribute-without-type" } ] }
            """);

        CollectionAssert.AreEquivalent(new[] { "lint-settings", "unknown-attribute-type", "attribute-without-type" },
            project.Lint().Findings.Select(finding => finding.Code).ToArray());
    }

    [TestMethod]
    [DataRow("""{ "off": [ { "rule": "attribute-without-tpye", "reason": "x" } ] }""", "attribute-without-type")]
    [DataRow("""{ "off": [ { "rule": "broken-json", "reason": "x" } ] }""", "--explain all")]
    [DataRow("""{ "offf": [] }""", "extraKeys")]
    [DataRow("""{ "names": { "control": [] } }""", "controls")]
    public void AMistakeInTheSettingsIsTold(string settings, string fix)
    {
        using var project = new LintProject().Write($"src/Crm.Models/{LintSettings.FileName}", settings);

        var finding = project.Lint().Findings.Single();

        Assert.AreEqual("lint-settings", finding.Code);
        StringAssert.Contains(finding.Fix, fix);
    }

    [TestMethod]
    public async Task ARuleIsExplainedWithAnExample()
    {
        using var project = new LintProject();

        var (code, text, _) = await project.Run("--explain", "own-id-attribute");

        Assert.AreEqual(0, code);
        StringAssert.Contains(text, "own-id-attribute (warning)");
        StringAssert.Contains(text, "\"Id\": { \"type\": \"string\" }");
        StringAssert.Contains(text, LintSettings.FileName);
    }

    [TestMethod]
    public async Task AllRulesAreListed()
    {
        using var project = new LintProject();

        var (code, text, _) = await project.Run("--explain", "all");

        Assert.AreEqual(0, code);
        Assert.AreEqual(Linter.Rules.Count, text.Trim().Split('\n').Length);
    }

    [TestMethod]
    public async Task ARuleThatDoesNotExistIsNotExplained()
    {
        using var project = new LintProject();

        var (code, _, error) = await project.Run("--explain", "own-id-atribute");

        Assert.AreEqual(1, code);
        StringAssert.Contains(error, "Did you mean 'own-id-attribute'?");
    }

    [TestMethod]
    public async Task AFolderWithoutAManifestIsToldInOneLine()
    {
        using var project = new LintProject();
        var console = new System.CommandLine.IO.TestConsole();

        var code = await System.CommandLine.CommandExtensions.InvokeAsync(new LintCommand(), [Path.Combine(project.Root, "apps")], console);

        Assert.AreEqual(1, code);
        StringAssert.Contains(console.Error.ToString(), "there is no manifest.json in");
    }

    [TestMethod]
    public async Task TheManifestIsFoundFromTheTopOfTheProject()
    {
        using var project = new LintProject(TwoMistakes);
        var console = new System.CommandLine.IO.TestConsole();

        var code = await System.CommandLine.CommandExtensions.InvokeAsync(new LintCommand(), [project.Root], console);

        Assert.AreEqual(1, code);
        StringAssert.Contains(console.Out.ToString(), "src/Crm.Models/manifest.json:3:22 error");
    }

    [TestMethod]
    public async Task ACommitThatGitDoesNotKnowIsTold()
    {
        using var project = new LintProject();
        Repository.Init(project.Root);

        var (code, _, error) = await project.Run("--since", "origin/main");

        Assert.AreEqual(1, code);
        StringAssert.Contains(error, "git does not know 'origin/main' here");
    }

    [TestMethod]
    public void AKeptVersionIsComparedWithTheCommitOneNames()
    {
        const string Kept = "src/Crm.Models/manifests/manifest.1.0.0.g.json";
        using var project = new LintProject().Write(Kept, """{ "version": "1.0.0", "entities": {} }""");
        Repository.Init(project.Root);
        using var repository = new Repository(project.Root);
        var author = new Signature("Test", "test@example.test", DateTimeOffset.UnixEpoch);
        LibGit2Sharp.Commands.Stage(repository, "*");
        var first = repository.Commit("A version", author, author);
        project.Write(Kept, """{ "version": "1.0.0", "entities": {}, "apps": {} }""");
        LibGit2Sharp.Commands.Stage(repository, "*");
        repository.Commit("The version is changed", author, author);

        // The change is in the last commit, so only a look at the one before it shows it.
        Assert.AreEqual(0, project.Lint().Findings.Count);
        Assert.AreEqual("kept-version-edited", project.Lint(first.Sha).Findings.Single().Code);
    }
}
