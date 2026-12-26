using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.CommandLine.Parsing;
using System.IO;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.Commands
{
    [TestClass]
    public class ManifestNewMigrationCommandTests
    {
        private const string Written = "{\r\n  // The first version.\r\n  \"version\": \"1.0.0\", \"entities\": {}\r\n}\r\n";

        private string _folder;

        [TestInitialize]
        public void CreateProject()
        {
            _folder = Directory.CreateTempSubdirectory("eavfw-").FullName;
            Directory.CreateDirectory(Path.Combine(_folder, "obj"));
            File.WriteAllText(Path.Combine(_folder, "manifest.json"), Written);
            File.WriteAllText(Path.Combine(_folder, "obj", "manifest.g.json"), """{ "version": "1.0.0" }""");
            Age("manifest.json", minutes: 2);
            Age("obj/manifest.g.json", minutes: 1);

            Repository.Init(_folder);
            Commit();
        }

        [TestCleanup]
        public void DeleteFolder()
        {
            // Git writes its files read-only, and Windows does not delete those.
            foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(_folder, recursive: true);
        }

        [TestMethod]
        public async Task TheVersionIsKeptAndTheManifestGetsTheNext()
        {
            Assert.AreEqual(0, await RunAsync());

            Assert.AreEqual("""{ "version": "1.0.0" }""", File.ReadAllText(Path.Combine(_folder, "manifests", "manifest.1.0.0.g.json")));
            Assert.AreEqual(Written.Replace("1.0.0", "1.0.1"), File.ReadAllText(Path.Combine(_folder, "manifest.json")));
        }

        [TestMethod]
        public async Task AKeptVersionIsNotKeptAgain()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "manifests"));
            File.WriteAllText(Path.Combine(_folder, "manifests", "manifest.1.0.0.g.json"), "{}");

            Assert.AreEqual(1, await RunAsync());

            Assert.AreEqual(Written, File.ReadAllText(Path.Combine(_folder, "manifest.json")));
        }

        [TestMethod]
        public async Task AManifestWithoutAVersionIsRefused()
        {
            File.WriteAllText(Path.Combine(_folder, "manifest.json"), """{ "entities": {} }""");
            Age("manifest.json", minutes: 2);
            Commit();

            Assert.AreEqual(1, await RunAsync());

            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "manifests")));
        }

        [DataTestMethod]
        [DataRow("manifest.json")]
        [DataRow("manifest.sales.json")]
        public async Task ACompleteManifestThatIsOutOfDateIsNotKept(string changed)
        {
            File.WriteAllText(Path.Combine(_folder, changed), Written);
            Commit();

            Assert.AreEqual(1, await RunAsync());

            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "manifests")));
            Assert.AreEqual(Written, File.ReadAllText(Path.Combine(_folder, "manifest.json")));
        }

        [TestMethod]
        public async Task ANewJsonSchemaDoesNotMakeTheCompleteManifestOutOfDate()
        {
            File.WriteAllText(Path.Combine(_folder, "manifest.schema.json"), "{}");

            Assert.AreEqual(0, await RunAsync());
        }

        private void Age(string file, int minutes) =>
            File.SetLastWriteTimeUtc(Path.Combine(_folder, file), DateTime.UtcNow.AddMinutes(-minutes));

        private void Commit()
        {
            using var repository = new Repository(_folder);
            LibGit2Sharp.Commands.Stage(repository, "manifest*.json");
            var author = new Signature("Ann", "ann@example.test", DateTimeOffset.UnixEpoch);
            repository.Commit("Change", author, author, new CommitOptions { AllowEmptyCommit = true });
        }

        private Task<int> RunAsync() =>
            new Parser(new ManifestNewMigrationCommand(TestLogger.Create<ManifestNewMigrationCommand>())).InvokeAsync([_folder]);
    }
}
