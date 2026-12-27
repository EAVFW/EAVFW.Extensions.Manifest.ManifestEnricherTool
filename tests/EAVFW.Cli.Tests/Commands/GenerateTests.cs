using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

[TestClass]
public class GenerateTests
{
    /// <summary>Edits of an app whose local database has version 1.0.0, with the version raised where the tables change.</summary>
    [DataTestMethod]
    [DataRow("view", 0, false, """ "Name": {}, "City": {} """, """ "Name": {} """)]
    [DataRow("new-table", 0, true, """ "Contact": {""", """ "Deal": { "pluralName": "Deals", "attributes": { "Name": { "isPrimaryField": true } } }, "Contact": {""")]
    [DataRow("new-column", 0, true, """ "City": { "type": "string" }""", """ "City": { "type": "string" }, "Phone": { "type": { "type": "string", "maxLength": 40 } }""")]
    [DataRow("new-required-column", 0, true, """ "City": { "type": "string" }""", """ "City": { "type": "string" }, "Number": { "type": { "type": "integer", "required": true } }""")]
    [DataRow("renamed-column", 0, true, "\"Tel\":", "\"Tel No\":")]
    [DataRow("required-on-used-column", 0, false, """ "maxLength": 40 """, """ "maxLength": 40, "required": true """)]
    [DataRow("other-type", 0, true, """ "maxLength": 40 """, """ "maxLength": 20 """)]
    [DataRow("new-key", 0, true, """ "pluralName": "Companies",""", """ "pluralName": "Companies", "keys": { "IX_City": ["City"] },""")]
    [DataRow("gone-column", 0, true, """ "Name": {}, "City": {} """, """ "Name": {} """, """, "City": { "type": "string" }""", "")]
    [DataRow("other-table-name", 0, true, "\"Contacts\"", "\"People\"")]
    [DataRow("version-in-use", 1, false, """ "City": { "type": "string" }""", """ "City": { "type": "string" }, "Phone": { "type": "string" }""")]
    [DataRow("misspelt-column", 1, false, """ "Name": {}, "City": {} """, """ "Name": {}, "Citty": {} """)]
    [DataRow("missing-entity", 1, false, """ "referenceType": "Company" """, """ "referenceType": "Compani" """)]
    [DataRow("broken-json", 1, false, """ "pluralName": "Contacts", """, """ "pluralName": "Contacts" """)]
    public async Task What_an_edit_does(string name, int code, bool raise, params string[] edits)
    {
        using var app = new TestApp(Plain(TestApp.Manifest));
        await app.StartAsync();
        for (var at = 0; at < edits.Length; at += 2)
            app.Edit(edits[at].Trim(), edits[at + 1].Trim());
        if (raise)
            app.Edit("1.0.0", "1.0.1");

        var before = app.Picture();
        var (json, answer, _) = await app.RunAsync("generate", "--json");
        TestApp.AssertExpected($"generate-{name}.json", answer);
        Assert.AreEqual(code, json, answer);
        using (JsonDocument.Parse(answer))
        {
        }

        if (code != 0)
            Assert.AreEqual(before, app.Picture(), "Something was written, although there is an error");
    }

    [TestMethod]
    public async Task The_text_for_people()
    {
        using var app = new TestApp();
        var first = await app.SucceedAsync("generate");
        await app.StartAsync();
        app.Edit("1.0.0", "1.0.1");
        app.Edit("\"City\": { \"type\": \"string\" }", "\"City\": { \"type\": \"string\" }, \"Phone\": { \"type\": \"string\" }");
        var changed = await app.SucceedAsync("generate");
        app.Edit("\"referenceType\": \"Company\"", "\"referenceType\": \"Compani\"");
        var (code, wrong, _) = await app.RunAsync("generate");

        Assert.AreEqual(1, code);
        TestApp.AssertExpected("generate.txt", string.Join("\n----------\n", first, changed, wrong));
    }

    [TestMethod]
    public async Task It_can_run_twice()
    {
        using var app = new TestApp();
        await app.StartAsync();
        app.Edit("\"Name\": {}, ", "");
        await app.SucceedAsync("generate");
        var made = app.Read("obj/manifest.g.json");

        using var second = JsonDocument.Parse(await app.SucceedAsync("generate", "--json"));

        Assert.AreEqual(made, app.Read("obj/manifest.g.json"));
        Assert.AreEqual(0, second.RootElement.GetProperty("written").GetArrayLength());
        Assert.AreEqual(0, second.RootElement.GetProperty("next").GetArrayLength());
        Assert.IsFalse(Directory.EnumerateFiles(app.Folder, "*.tmp", SearchOption.AllDirectories).Any());
    }

    [TestMethod]
    public async Task What_was_made_is_newer_than_the_manifest_also_when_it_is_the_same()
    {
        using var app = new TestApp();
        await app.SucceedAsync("generate");
        app.ManifestText += "\n";
        File.SetLastWriteTimeUtc(Path.Combine(app.Folder, "obj", "manifest.g.json"), DateTime.UtcNow.AddHours(-1));

        await app.SucceedAsync("generate");

        // The build makes it again if not.
        Assert.IsTrue(File.GetLastWriteTimeUtc(Path.Combine(app.Folder, "obj", "manifest.g.json")) >= File.GetLastWriteTimeUtc(Path.Combine(app.Folder, "manifest.json")));
    }

    [TestMethod]
    public async Task A_generation_that_breaks_leaves_the_files_and_the_current_folder()
    {
        using var app = new TestApp();
        await app.StartAsync();
        var folder = Directory.GetCurrentDirectory();
        // No rule knows this function, and the generation stops at it.
        app.Edit("\"type\": \"string\" }\n", "\"type\": \"[nofunction('a')]\" }\n");
        var before = app.Picture();

        var (code, answer, _) = await app.RunAsync("generate", "--json");

        Assert.AreEqual(1, code, answer);
        Assert.AreEqual(before, app.Picture());
        Assert.AreEqual(folder, Directory.GetCurrentDirectory());
        using var json = JsonDocument.Parse(answer);
        Assert.AreEqual("cannot-generate", json.RootElement.GetProperty("findings")[0].GetProperty("code").GetString(), answer);
    }

    [TestMethod]
    public async Task Without_the_copy_of_the_database_it_goes_by_the_newest_kept_version()
    {
        using var app = new TestApp();
        await app.SucceedAsync("generate");
        app.Commit();
        await app.SucceedAsync("new-version");
        app.Edit("\"City\": { \"type\": \"string\" }", "\"City\": { \"type\": \"string\" }, \"Phone\": { \"type\": \"string\" }");

        StringAssert.Contains(await app.SucceedAsync("generate"), "compared with version 1.0.0, the newest in manifests/. What the local database has is not known");
        using var json = JsonDocument.Parse(await app.SucceedAsync("generate", "--json"));
        Assert.AreEqual("kept-version", json.RootElement.GetProperty("comparedWith").GetProperty("source").GetString());
    }

    [TestMethod]
    public async Task The_version_after_a_required_attribute_sets_the_demand()
    {
        using var app = new TestApp();
        await app.StartAsync();
        await app.SucceedAsync("new-version");
        app.Edit("\"City\": { \"type\": \"string\" }", "\"City\": { \"type\": \"string\" }, \"Number\": { \"type\": { \"type\": \"integer\", \"required\": true } }");
        await app.StartAsync();

        using var json = JsonDocument.Parse(await app.SucceedAsync("new-version", "--json"));

        Assert.AreEqual("now-required", json.RootElement.GetProperty("changes").EnumerateArray().Single().GetProperty("kind").GetString());
    }

    [TestMethod]
    public async Task Sql_server_needs_a_script_unless_it_is_upgraded_at_start()
    {
        using var app = new TestApp();
        app.Write("apps/Crm.AppHost/AppHost.cs", "app\n    .WithSqlServerDB(configureSqlServer: sql => sql.WithDbGate());");
        StringAssert.Contains(await app.SucceedAsync("generate"), "npm run eavfw-gen-migrations");

        app.Write("apps/Crm.AppHost/AppHost.cs", "app\n    .WithSqlServerDB(configureSqlServer: sql => sql.WithDbGate(), upgradeOnStart: true);");
        Assert.IsFalse((await app.SucceedAsync("generate")).Contains("npm run"));
    }

    [TestMethod]
    public async Task Tools_of_different_versions_are_told()
    {
        using var app = new TestApp();
        string Tools(string version) => $$"""{ "tools": { "eavfw": { "version": "4.2.0" }, "eavfw.extensions.manifest.manifestenrichertool": { "version": "{{version}}" } } }""";
        app.Write(".config/dotnet-tools.json", Tools("4.2.0"));
        Assert.IsFalse((await app.SucceedAsync("generate")).Contains("tool-versions-differ"));

        app.Write(".config/dotnet-tools.json", Tools("4.1.0"));
        StringAssert.Contains(await app.SucceedAsync("generate"), "tool-versions-differ");
    }

    /// <summary>The places that the edits name are written with one line each.</summary>
    private static string Plain(string manifest) => manifest.ReplaceLineEndings("\n").Replace("},\n        \"City\"", "}, \"City\"");
}
