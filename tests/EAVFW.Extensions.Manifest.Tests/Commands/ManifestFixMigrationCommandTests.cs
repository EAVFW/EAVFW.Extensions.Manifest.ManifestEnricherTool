using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using LibGit2Sharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.CommandLine;
using System.CommandLine.IO;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.Commands
{
    /// <summary>What stops <c>fix-migration</c> before it reaches a database. Then no file is changed.</summary>
    [TestClass]
    public class ManifestFixMigrationCommandTests
    {
        private const string Written = """{ "version": "1.0.2" }""";
        private const string Kept = """{ "version": "1.0.1" }""";

        /// <summary>Nothing listens on port 1.</summary>
        private const string NoServer = "Server=127.0.0.1,1; Connect Timeout=1; User ID=sa; Password=none; TrustServerCertificate=True";

        private readonly TestConsole _console = new TestConsole();
        private string _folder;

        [TestInitialize]
        public void CreateProject()
        {
            _folder = Directory.CreateTempSubdirectory("eavfw-").FullName;
            Directory.CreateDirectory(Path.Combine(_folder, "manifests"));
            File.WriteAllText(Path.Combine(_folder, "manifest.json"), Written);
            File.WriteAllText(Path.Combine(_folder, "manifests", "manifest.1.0.1.g.json"), Kept);

            Repository.Init(_folder);
            using var repository = new Repository(_folder);
            LibGit2Sharp.Commands.Stage(repository, "*");
            var author = new Signature("Ann", "ann@example.test", DateTimeOffset.UnixEpoch);
            repository.Commit("Change", author, author);
        }

        [TestCleanup]
        public void DeleteFolder()
        {
            // Git writes its files read-only, and Windows does not delete those.
            foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(_folder, recursive: true);
        }

        [DataTestMethod]
        [DataRow("--connection-string", NoServer, DisplayName = "No version")]
        [DataRow("-v", "one", "--connection-string", NoServer, DisplayName = "Not a version")]
        [DataRow("-v", "1.0.1", DisplayName = "No database")]
        [DataRow("-v", "1.0.0", "--connection-string", NoServer, DisplayName = "A version that is not kept")]
        [DataRow("-v", "1.0.1", "--connection-string", NoServer, DisplayName = "A server that does not answer")]
        [DataRow("-v", "1.0.1", "--connection-string", "nonsense", DisplayName = "Not a connection string")]
        public async Task ARunThatStopsFailsAndChangesNothing(params string[] arguments)
        {
            var command = new ManifestFixMigrationCommand(TestLogger.Create<ManifestFixMigrationCommand>());

            Assert.AreEqual(1, await command.InvokeAsync(["--project-path", _folder, .. arguments], _console));

            Assert.AreEqual(Written, File.ReadAllText(Path.Combine(_folder, "manifest.json")));
            Assert.AreEqual(Kept, File.ReadAllText(Directory.GetFiles(Path.Combine(_folder, "manifests")).Single()));
        }

        [TestMethod]
        public async Task TheNamesInTheHistoryStartWithTheSchemaWhenNothingElseIsGiven()
        {
            var command = new ManifestFixMigrationCommand(TestLogger.Create<ManifestFixMigrationCommand>());

            await command.InvokeAsync(["--project-path", _folder, "-v", "1.0.1", "--connection-string", NoServer], _console);
            await command.InvokeAsync(["--project-path", _folder, "-v", "1.0.1", "--connection-string", NoServer, "--schema", "sales"], _console);

            StringAssert.Contains(_console.Out.ToString(), "[dbo].[__MigrationsHistory], where 1.0.1 is 'dbo_1_0_1'");
            StringAssert.Contains(_console.Out.ToString(), "[sales].[__MigrationsHistory], where 1.0.1 is 'sales_1_0_1'");
        }
    }
}
