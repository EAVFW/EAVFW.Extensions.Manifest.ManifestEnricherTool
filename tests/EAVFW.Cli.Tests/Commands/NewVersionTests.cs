using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

[TestClass]
public class NewVersionTests
{
    private const string City = "\"City\": { \"type\": \"string\" }";

    [DataTestMethod]
    [DataRow(true, DisplayName = "With the copy of what the database has")]
    [DataRow(false, DisplayName = "With the last commit")]
    public async Task Before_the_edit(bool isStarted)
    {
        using var app = new TestApp();
        app.Commit();
        if (isStarted)
            await app.StartAsync();
        else
            await app.SucceedAsync("generate");
        var made = app.Read("obj/manifest.g.json");
        var written = app.ManifestText;

        var answer = await app.SucceedAsync("new-version");

        StringAssert.Contains(answer, isStarted ? "as the local database has it" : "as it is in the last commit");
        Assert.AreEqual(made, app.Read("manifests/manifest.1.0.0.g.json"));
        Assert.AreEqual(written.Replace("1.0.0", "1.0.1"), app.ManifestText);
        Assert.AreEqual(made.Replace("\"1.0.0\"", "\"1.0.1\""), app.Read("obj/manifest.g.json"));
    }

    [DataTestMethod]
    [DataRow(true, DisplayName = "With the copy of what the database has")]
    [DataRow(false, DisplayName = "With the last commit")]
    public async Task After_the_edit_the_version_without_it_is_kept(bool isStarted)
    {
        using var app = new TestApp();
        app.Commit();
        if (isStarted)
            await app.StartAsync();
        app.Edit(City, City + ", \"Phone\": { \"type\": \"string\" }");
        if (isStarted)
            Assert.AreEqual(1, (await app.RunAsync("generate")).Code);

        var (code, answer, error) = await app.RunAsync("new-version", "--json");

        Assert.AreEqual(0, code, answer + error);
        TestApp.AssertExpected($"new-version-after-the-edit-{(isStarted ? "database" : "commit")}.json", answer);
        Assert.IsFalse(app.Read("manifests/manifest.1.0.0.g.json").Contains("Phone"));
        StringAssert.Contains(app.Read("obj/manifest.g.json"), "Phone");
        StringAssert.Contains(app.ManifestText, "Phone");
    }

    [TestMethod]
    public async Task A_second_time_says_that_it_is_begun_and_writes_nothing()
    {
        using var app = new TestApp();
        app.Commit();
        await app.StartAsync();
        await app.SucceedAsync("new-version");
        var before = app.Picture();

        StringAssert.Contains(await app.SucceedAsync("new-version"), "1.0.1 is begun already, and the local database does not have it. Go on.");

        // Nobody knows what the database has.
        File.Delete(Path.Combine(app.Folder, "obj", "manifest.applied.g.json"));
        var (code, answer, _) = await app.RunAsync("new-version");
        Assert.AreEqual(1, code);
        StringAssert.Contains(answer, "1.0.1 is begun and not committed, and I cannot see if a database has it.");
        StringAssert.Contains(answer, "commit first");
        Assert.AreEqual(before.Split('\n').Length - 1, app.Picture().Split('\n').Length);
        Assert.IsFalse(app.Has("manifests/manifest.1.0.1.g.json"));
    }

    /// <summary>A version without other tables is in the database too, so a column in the same version would never come.</summary>
    [TestMethod]
    public async Task A_version_with_only_a_view_and_then_a_column()
    {
        using var app = new TestApp();
        app.Commit();
        await app.StartAsync();
        await app.SucceedAsync("new-version");
        app.Edit("\"Name\": {}, ", "");
        await app.StartAsync();

        app.Edit(City, City + ", \"Phone\": { \"type\": \"string\" }");
        var (code, answer, _) = await app.RunAsync("generate");
        Assert.AreEqual(1, code);
        StringAssert.Contains(answer, "The local database already has version 1.0.1");

        await app.SucceedAsync("new-version");
        Assert.IsTrue(app.Has("manifests/manifest.1.0.1.g.json"));
        StringAssert.Contains(await app.SucceedAsync("generate"), "Companies.Phone  new column, text");
    }

    [TestMethod]
    public async Task When_it_stops_half_way_one_runs_it_again()
    {
        using var app = new TestApp();
        app.Commit();
        await app.StartAsync();
        var manifest = Path.Combine(app.Folder, "manifest.json");
        File.SetAttributes(manifest, FileAttributes.ReadOnly);

        Assert.AreEqual(3, (await app.RunAsync("new-version")).Code);
        StringAssert.Contains(app.ManifestText, "1.0.0");

        File.SetAttributes(manifest, FileAttributes.Normal);
        await app.SucceedAsync("new-version");

        StringAssert.Contains(app.ManifestText, "1.0.1");
        CollectionAssert.AreEqual(new[] { "manifest.1.0.0.g.json" },
            Directory.GetFiles(Path.Combine(app.Folder, "manifests")).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public async Task A_version_that_is_kept_already_stays_as_it_is()
    {
        using var app = new TestApp();
        app.Write("src/Crm.Models/manifests/manifest.1.0.0.g.json", TestApp.Manifest);

        await app.SucceedAsync("new-version");

        Assert.AreEqual(TestApp.Manifest, app.Read("manifests/manifest.1.0.0.g.json"));
        StringAssert.Contains(app.ManifestText, "1.0.1");
    }

    [TestMethod]
    public async Task A_mistake_in_the_edit_is_told_and_the_version_is_begun()
    {
        using var app = new TestApp();
        await app.StartAsync();
        app.Edit("\"referenceType\": \"Company\"", "\"referenceType\": \"Compani\"");

        var (code, answer, _) = await app.RunAsync("new-version", "--json");

        Assert.AreEqual(1, code);
        using var json = JsonDocument.Parse(answer);
        CollectionAssert.AreEqual(new[] { "src/Crm.Models/manifests/manifest.1.0.0.g.json", "src/Crm.Models/manifest.json" },
            json.RootElement.GetProperty("written").EnumerateArray().Select(file => file.GetString()).ToArray());
        StringAssert.Contains(json.RootElement.GetProperty("next")[0].GetString(), "dotnet eavfw generate");
    }

    [DataTestMethod]
    [DataRow("{ \"version\": \"1.0.0\", ")]
    [DataRow("{ \"entities\": {} }")]
    public async Task A_manifest_without_a_version_is_left_alone(string manifest)
    {
        using var app = new TestApp(manifest);
        var before = app.Picture();

        Assert.AreEqual(1, (await app.RunAsync("new-version")).Code);

        Assert.AreEqual(before, app.Picture());
    }

    [TestMethod]
    public async Task Parts_of_the_manifest_come_from_the_commit_too()
    {
        using var app = new TestApp();
        app.Write("src/Crm.Models/manifest.sales.json", """{ "entities": { "Deal": { "pluralName": "Deals", "attributes": { "Name": { "isPrimaryField": true } } } } }""");
        app.Commit();
        app.Write("src/Crm.Models/manifest.sales.json", """{ "entities": { "Deal": { "pluralName": "Deals", "attributes": { "Name": { "isPrimaryField": true }, "Phone": { "type": "string" } } } } }""");

        StringAssert.Contains(await app.SucceedAsync("new-version"), "Deals.Phone");

        StringAssert.Contains(app.Read("manifests/manifest.1.0.0.g.json"), "\"Deal\"");
        Assert.IsFalse(app.Read("manifests/manifest.1.0.0.g.json").Contains("Phone"));
    }
}
