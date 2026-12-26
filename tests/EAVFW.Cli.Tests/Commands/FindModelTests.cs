using EAVFW.Cli.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

[TestClass]
public class FindModelTests
{
    [DataTestMethod]
    [DataRow("")]
    [DataRow("apps/Crm.AppHost")]
    [DataRow("src")]
    [DataRow("src/Crm.Models")]
    [DataRow("src/Crm.Models/manifests")]
    public async Task It_is_found_from_every_folder_of_the_app(string folder)
    {
        using var app = new TestApp();
        Directory.CreateDirectory(Path.Combine(app.Folder, "manifests"));

        var (code, answer, _) = await RunInAsync(Path.Combine(app.Root, folder), "show");

        Assert.AreEqual(0, code, answer);
    }

    [TestMethod]
    public async Task Of_two_models_one_must_be_named()
    {
        using var app = new TestApp();
        app.AddModel("Shop.Models", TestApp.Manifest);

        var (code, answer, _) = await RunInAsync(app.Root, "show", "--json");
        TestApp.AssertExpected("two-models.json", answer);
        Assert.AreEqual(2, code);

        Assert.AreEqual(0, (await RunInAsync(app.Root, "show", "--model", "src/Shop.Models")).Code);
        Assert.AreEqual(0, (await RunInAsync(Path.Combine(app.Root, "src", "Crm.Models", "..", "Shop.Models"), "show")).Code);
    }

    [TestMethod]
    public async Task It_does_not_look_above_the_repository()
    {
        using var app = new TestApp();
        Directory.CreateDirectory(Path.Combine(app.Root, "other", ".git"));

        Assert.AreEqual(2, (await RunInAsync(Path.Combine(app.Root, "other"), "show")).Code);
    }

    [TestMethod]
    public async Task The_project_can_name_another_manifest()
    {
        using var app = new TestApp();
        app.Write("src/Crm.Models/model.json", TestApp.Manifest.Replace("Contact", "Person"));
        app.Write("src/Crm.Models/Crm.Models.csproj", """<Project><PropertyGroup><ManifestPath Condition="$(ManifestPath) == ''">model.json</ManifestPath></PropertyGroup></Project>""");

        StringAssert.Contains(await app.SucceedAsync("show"), "Person");
    }

    [TestMethod]
    public async Task A_folder_without_a_model_is_a_wrong_call()
    {
        var (code, answer, _) = await Cli.RunAsync("generate", "--model", "nowhere", "--json");
        Assert.AreEqual(2, code);
        StringAssert.Contains(answer, "There is no folder 'nowhere'.");
    }

    [TestMethod]
    public void A_slash_after_the_folder_changes_nothing()
    {
        using var app = new TestApp();
        Assert.AreEqual(app.Root, AppModel.Find(app.Folder + Path.DirectorySeparatorChar).Root);
    }

    [TestMethod]
    public async Task An_empty_folder_is_a_wrong_call() =>
        Assert.AreEqual(2, (await Cli.RunAsync("show", "--model", "")).Code);

    [TestMethod]
    public async Task The_prefix_comes_from_the_project_or_from_the_build()
    {
        using var app = new TestApp();
        Assert.AreEqual("Crm", await AppModel.Find(app.Folder).GetPrefixAsync(default));

        app.Write("src/Crm.Models/Crm.Models.csproj", "<Project><PropertyGroup><Start>Ac</Start><CustomizationPrefix>$(Start)me</CustomizationPrefix></PropertyGroup></Project>");
        Assert.AreEqual("Acme", await AppModel.Find(app.Folder).GetPrefixAsync(default));

        // It is only asked for when the manifest needs it.
        app.Write("src/Crm.Models/Crm.Models.csproj", "<Project />");
        Assert.IsNull(await AppModel.Find(app.Folder).GetPrefixAsync(default));
    }

    private static async Task<(int Code, string Out, string Error)> RunInAsync(string folder, params string[] args)
    {
        var before = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(folder);
        try
        {
            return await Cli.RunAsync(args);
        }
        finally
        {
            Directory.SetCurrentDirectory(before);
        }
    }
}
