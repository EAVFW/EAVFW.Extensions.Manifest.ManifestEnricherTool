using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

/// <summary>What is right must give no finding, and what is wrong must be told so that one can repair it from the text alone.</summary>
[TestClass]
public class FairFindingsTests
{
    private static LintFinding[] Lint(string manifest)
    {
        using var project = new LintProject(manifest);
        return [.. project.Lint().Findings];
    }

    private static LintFinding[] LintAttribute(string key, string attribute) => Lint($$"""
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "{{key}}": {{attribute}}
        } } } }
        """);

    private static LintFinding[] LintOptions(string options) =>
        LintAttribute("Stage", $$"""{ "type": { "type": "choice", "name": "Order Stage", "options": {{options}} } }""");

    [TestMethod]
    [DataRow("Main", """ "type": "Main" """, DisplayName = "By the key of the form")]
    [DataRow("Other", """ "type": "Main", "name": "Main" """, DisplayName = "By the name in the list")]
    public void AListOfRelatedRecordsFindsItsForm(string key, string list)
    {
        Assert.AreEqual(0, LintRelated(key, list).Length);
    }

    [TestMethod]
    public void AListOfRelatedRecordsWithoutATypeIsTold()
    {
        var finding = LintRelated("Main", "").Single();

        Assert.AreEqual("form-type-wrong", finding.Code);
        StringAssert.Contains(finding.Fix, "\"type\": \"Main\"");
    }

    private static LintFinding[] LintRelated(string key, string list) => Lint($$"""
        { "entities": {
          "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } },
            "forms": { "Main": { "type": "Main",
              "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDERS": {} } } } } } },
              "columns": { "Name": { "tab": "GENERAL", "column": "LEFT", "section": "ORDERS" } } } } },
          "Order": { "pluralName": "Orders", "attributes": { "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer", "forms": { "{{key}}": {
              "tab": "GENERAL", "column": "LEFT", "section": "ORDERS" {{(string.IsNullOrWhiteSpace(list) ? "" : "," + list)}} } } } } } }
        } }
        """);

    [TestMethod]
    [DataRow("New")]
    [DataRow("In Progress")]
    [DataRow("Yes/No")]
    [DataRow("class", DisplayName = "It gets a capital letter")]
    [DataRow("Færdig")]
    public void AnOptionThatIsANameInCodeIsFine(string option)
    {
        Assert.AreEqual(0, LintOptions($$"""{ "{{option}}": 1 }""").Length);
    }

    [TestMethod]
    [DataRow("In-Transit", "\"In Transit\": { \"value\": 7, \"text\": \"In-Transit\" }")]
    [DataRow("50%", "\"Option 50\": { \"value\": 7, \"text\": \"50%\" }")]
    [DataRow("Won (late)", "\"Won late\": { \"value\": 7, \"text\": \"Won (late)\" }")]
    [DataRow("?", "\"Other\": { \"value\": 7, \"text\": \"?\" }")]
    public void AnOptionThatIsNoNameInCodeGetsOneThatIs(string option, string fix)
    {
        var finding = LintOptions($$"""{ "{{option}}": 7 }""").Single();

        Assert.AreEqual("name-not-for-code", finding.Code);
        StringAssert.Contains(finding.Fix, fix);
        Assert.AreEqual(0, LintOptions($"{{ {fix} }}").Length);
    }

    [TestMethod]
    [DataRow("Price (USD)")]
    [DataRow("Profit & Loss")]
    [DataRow("Order")]
    [DataRow("2nd Name")]
    [DataRow("Done?")]
    [DataRow("class")]
    public void AnAttributeThatIsNoNameInCodeIsTold(string key)
    {
        var codes = LintAttribute(key, """{ "type": "string" }""").Select(finding => finding.Code).ToArray();

        string[] expected = key switch
        {
            "Order" => ["attribute-named-as-its-entity"],
            "2nd Name" or "Done?" or "class" => ["name-not-for-code"],
            _ => [],
        };
        CollectionAssert.AreEqual(expected, codes);
    }

    [TestMethod]
    [DataRow("stage eq 'Offer sent'", "Write 'stage eq 2'.")]
    [DataRow("name eq 'New' and stage ne 'new'", "Write 'stage ne 1'.")]
    [DataRow("stage eq 'Gone'", "The numbers are 1 for 'New', 2 for 'Offer sent'.")]
    [DataRow("stage eq 2", null)]
    [DataRow("name eq 'New'", null)]
    [DataRow("name eq 'stage eq ''New'''", null)]
    public void AChoiceIsComparedWithItsNumber(string filter, string fix)
    {
        using var project = new LintProject($$"""
            { "entities": { "Deal": { "pluralName": "Deals", "views": { "All": { "filter": "{{filter}}", "columns": { "Name": {} } } }, "attributes": {
              "Name": { "type": "string", "isPrimaryField": true },
              "Stage": { "type": { "type": "choice", "name": "Deal Stage", "options": { "New": 1, "Offer sent": { "value": 2 } } } }
            } } } }
            """);

        CollectionAssert.AreEqual(fix == null ? [] : new[] { fix }, project.Lint().Findings.Select(finding => finding.Fix).ToArray());
    }

    /// <summary>With two lookups from the same entity, each list has the name of its lookup too.</summary>
    [TestMethod]
    [DataRow("Notes", "Deal", true)]
    [DataRow("Notes", "Deal,Old Deal", false)]
    [DataRow("Deal Notes", "Deal,Old Deal", true)]
    [DataRow("Text", "Deal", false)]
    public void AnAttributeMayNotTakeTheNameOfAList(string key, string lookups, bool isWrong)
    {
        var links = string.Concat(lookups.Split(',').Select(name => $$""", "{{name}}": { "type": { "type": "lookup", "referenceType": "Deal" } }"""));
        using var project = new LintProject($$"""
            { "entities": {
              "Deal": { "pluralName": "Deals", "attributes": { "Name": { "type": "string", "isPrimaryField": true }, "{{key}}": { "type": "multilinetext" } } },
              "Note": { "pluralName": "Notes", "attributes": { "Name": { "type": "string", "isPrimaryField": true }{{links}} } }
            } }
            """);

        CollectionAssert.AreEqual(isWrong ? new[] { "attribute-named-as-record-list" } : [], project.Lint().Findings.Select(finding => finding.Code).ToArray());
    }

    /// <summary>An app can also use the names without code, and then it works.</summary>
    [TestMethod]
    [DataRow("<EAVFrameworkSourceGenerator>True</EAVFrameworkSourceGenerator>", LintSeverity.Error)]
    [DataRow("", LintSeverity.Warning)]
    public void ANameForCodeIsAnErrorOnlyWhereCodeIsMade(string property, LintSeverity severity)
    {
        using var project = new LintProject("""
            { "entities": { "Order": { "pluralName": "Orders", "attributes": {
              "2nd Name": { "type": "string", "isPrimaryField": true }, "Order": { "type": "string" }
            } } } }
            """).Write("src/Crm.Models/Crm.Models.csproj", $"<Project><PropertyGroup>{property}</PropertyGroup></Project>");

        CollectionAssert.AreEqual(new[] { severity, severity }, project.Lint().Findings.Select(finding => finding.Severity).ToArray());
    }

    [TestMethod]
    [DataRow("views", LintSeverity.Error)]
    [DataRow("forms", LintSeverity.Warning)]
    public void AMisspeltColumnIsAnErrorInAView(string place, LintSeverity severity)
    {
        var finding = Lint($$"""
            { "entities": { "Order": { "pluralName": "Orders", "{{place}}": { "All": { "columns": { "Numbr": {} } } },
              "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
            """).Single(finding => finding.Code == "column-names-unknown-attribute");

        Assert.AreEqual(severity, finding.Severity);
        Assert.AreEqual("Write 'Number', the key of the attribute.", finding.Fix);
    }

    [TestMethod]
    public void AListOfColumnsIsAWarningAsTheRestOfTheAppWorks()
    {
        var finding = Lint("""
            { "entities": { "Order": { "pluralName": "Orders", "views": { "All": { "columns": ["Number"] } },
              "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
            """).Single();

        Assert.AreEqual("list-instead-of-object", finding.Code);
        Assert.AreEqual(LintSeverity.Warning, finding.Severity);
        StringAssert.Contains(finding.Fix, "\"columns\": { \"Number\": {} }");
    }

    [TestMethod]
    public void OptionsWrittenAsAListGetTheirNumbers()
    {
        var finding = LintOptions("""["New", "Won"]""").Single();

        Assert.AreEqual("list-instead-of-object", finding.Code);
        StringAssert.Contains(finding.Fix, """ "options": { "New": 0, "Won": 1 }.""");
    }

    [TestMethod]
    public void ANameOfAnEntityAsATypeBecomesALookup()
    {
        StringAssert.Contains(LintAttribute("Previous", """{ "type": "Order" }""").Single().Fix, "\"referenceType\": \"Order\"");
    }

    /// <summary>The advice was to remove them, and that loses what somebody wrote.</summary>
    [TestMethod]
    [DataRow("""{ "entities": {}, "Order": { "pluralName": "Orders", "attributes": {} } }""", "Move it into 'entities'.")]
    [DataRow("""{ "entities": { "Order": { "pluralName": "Orders", "attributes": {}, "Number": { "type": "string" } } } }""", "Move it into 'attributes'.")]
    [DataRow("""{ "entities": { "Order": { "pluralName": "Orders", "attributes": {}, "views": { "All": { "fields": {} } } } } }""", "Write 'columns'.")]
    public void AKeyInTheWrongPlaceIsMoved(string manifest, string advice)
    {
        StringAssert.Contains(Lint(manifest).Single(finding => finding.Code == "unknown-key").Fix, advice);
    }

    [TestMethod]
    public void TheAdviceKeepsTheTypeThatIsWritten()
    {
        var finding = LintAttribute("Total", """{ "required": true, "type": { "type": "decimal", "sql": { "precision": 18 } } }""").Single(finding => finding.Code == "required-in-wrong-place");

        Assert.AreEqual(LintSeverity.Warning, finding.Severity);
        Assert.IsFalse(finding.Fix.Contains("\"type\": { \"type\": \"decimal\", \"required\": true }"), finding.Fix);
        StringAssert.Contains(finding.Fix, "\"required\": true");
    }

    [TestMethod]
    public void AnAppThatIsNotThereIsAWarningAsTheEntryIsShown()
    {
        var finding = Lint("""
            { "apps": { "Shop": {} }, "entities": { "Order": { "pluralName": "Orders", "sitemap": { "app": "Store", "area": "Sales" },
              "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
            """).Single();

        Assert.AreEqual("sitemap-without-app", finding.Code);
        Assert.AreEqual(LintSeverity.Warning, finding.Severity);
    }

    [TestMethod]
    [DataRow("choices", "Order Tag", DisplayName = "The entity that is made for choices")]
    [DataRow("lookup", "Order", DisplayName = "An entity of the manifest")]
    public void ALookupMayPointAtWhatTheGenerationMakes(string type, string target)
    {
        var tags = type == "choices" ? """ "Tags": { "type": { "type": "choices", "name": "Order Tag", "options": { "New": 1 } } }, """ : "";
        var findings = Lint($$"""
            { "entities": { "Order": { "pluralName": "Orders", "attributes": { {{tags}}
              "Number": { "type": "string", "isPrimaryField": true },
              "Previous": { "type": { "type": "lookup", "referenceType": "{{target}}" } }
            } } } }
            """);

        Assert.IsFalse(findings.Any(finding => finding.Code == "lookup-to-unknown-entity"));
    }

    private const string Extension = """
        { "entities": { "Order": { "TPT": "Record", "sitemap": "[variables('sitemaps').sales]", "attributes": {
          "[merge()]": "[variables('audit')]",
          "Buyer": { "type": { "type": "lookup", "referenceType": "Customer" } }
        } } } }
        """;

    /// <summary>An extension uses entities and variables of the app it is installed in.</summary>
    [TestMethod]
    public void AnExtensionAloneIsNotBlamedForWhatTheAppHas()
    {
        using var project = new LintProject().Write("extension/manifest.extensions.json", Extension);

        var result = Linter.Run(Path.Combine(project.Root, "extension"), "manifest.extensions.json");

        Assert.AreEqual(0, result.Findings.Count, string.Join('\n', result.Findings));
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    [DataRow("\r")]
    public void EveryLineEndCountsAsOneLine(string end)
    {
        string[] lines = ["{ \"entities\": { \"Order\": { \"pluralName\": \"Orders\", \"attributes\": {", "  \"Number\": { \"type\": \"string\", \"isPrimaryField\": true },",
            "  \"Phone\": { \"type\": \"phone\" }", "} } } }"];

        var position = Lint(string.Join(end, lines)).Single().Position;

        Assert.AreEqual((3, 22), (position.Line, position.Column));
    }

    /// <summary>Some programs write a manifest in one line. The time grew with the square of its length.</summary>
    [TestMethod]
    public void ALargeManifestInOneLineIsReadInSeconds()
    {
        var attributes = string.Join(",", Enumerable.Range(0, 60).Select(number => $"\"Note {number}\":{{\"type\":\"string\"}}"));
        var entities = string.Join(",", Enumerable.Range(0, 400).Select(number =>
            $"\"Item {number}\":{{\"pluralName\":\"Items {number}\",\"attributes\":{{\"Name\":{{\"type\":\"string\",\"isPrimaryField\":true}},{attributes}}}}}"));
        var watch = Stopwatch.StartNew();

        Assert.AreEqual(0, Lint($"{{\"entities\":{{{entities}}}}}").Length);

        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(30), $"It took {watch.Elapsed}.");
    }

    [TestMethod]
    public async Task APartIsReadTogetherWithItsManifest()
    {
        using var project = new LintProject().Write("src/Crm.Models/manifest.sales.json", """
            { "entities": { "Line": { "pluralName": "Lines", "attributes": {
              "Name": { "type": "string", "isPrimaryField": true },
              "Order": { "type": { "type": "lookup", "referenceType": "Orders" } }
            } } } }
            """);
        var console = new System.CommandLine.IO.TestConsole();

        await System.CommandLine.CommandExtensions.InvokeAsync(new ManifestEnricherTool.Commands.LintCommand(),
            [Path.Combine(project.Models, "manifest.sales.json")], console);

        StringAssert.Contains(console.Out.ToString(), "error lookup-to-unknown-entity entities/Line/attributes/Order: ");
        StringAssert.Contains(console.Out.ToString(), "Write 'Order'.");
    }
}
