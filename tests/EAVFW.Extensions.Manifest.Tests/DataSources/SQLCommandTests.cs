using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using System.IO;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.DataSources
{
    /// <summary>
    /// Writes the script of a small manifest through the command.
    /// </summary>
    [TestClass]
    public class SQLCommandTests
    {
        private const string Manifest = """
            {
              "version": "1.0.0",
              "entities": {
                "Party": {
                  "schemaName": "Party", "logicalName": "party", "pluralName": "Parties", "collectionSchemaName": "Parties",
                  "attributes": {
                    "Id": { "schemaName": "Id", "logicalName": "id", "isPrimaryKey": true, "type": { "type": "guid" } },
                    "Name": { "schemaName": "Name", "logicalName": "name", "isPrimaryField": true, "type": { "type": "string", "maxLength": 100 } }
                  }
                }
              }
            }
            """;

        /// <summary>The scripts for SQL Server name the same version on .NET 8 as they always have.</summary>
        private static string SqlServerProductVersion =>
#if NET8_0
            "9.0.0";
#else
            ProductInfo.GetVersion();
#endif

        private readonly TestConsole _console = new TestConsole();
        private string _folder;

        [TestInitialize]
        public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("eavfw-").FullName;

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

        [TestMethod]
        public async Task SqlServerGetsAScript()
        {
            var script = await GenerateAsync("SqlServer");

            StringAssert.Contains(script, "CREATE TABLE [$(DBSchema)].[Parties]");
            StringAssert.Contains(script, $"VALUES (N'$(DBSchema)_1_0_0', N'{SqlServerProductVersion}');");
        }

        [DataTestMethod]
        [DataRow("PostgreSql", "CREATE TABLE \"$(DBSchema)\".\"Parties\"")]
        [DataRow("Sqlite", "CREATE TABLE \"Parties\"")]
        public async Task TheOtherSourcesGetAScript(string source, string table)
        {
            var script = await GenerateAsync(source);

            StringAssert.Contains(script, table);
            StringAssert.Contains(script, $"'$(DBSchema)_1_0_0', '{ProductInfo.GetVersion()}'");
        }

        [DataTestMethod]
        [DataRow("SqlServer")]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task AnEntityWithoutAPluralNameIsNamed(string source)
        {
            var manifest = Manifest.Replace("\"pluralName\": \"Parties\", \"collectionSchemaName\": \"Parties\",", "");

            Assert.AreEqual(1, await RunAsync(manifest, "--data-source", source));

            StringAssert.Contains(_console.Error.ToString(), "The entity 'Party' has no pluralName");
        }

        [DataTestMethod]
        [DataRow("SqlServer")]
        [DataRow("PostgreSql")]
        [DataRow("Sqlite")]
        public async Task WithoutTheSecurityModelTheScriptOfPermissionsIsLeftOut(string source)
        {
            Assert.AreEqual(0, await RunAsync(Manifest, "--data-source", source));

            StringAssert.Contains(_console.Out.ToString(), "no entity 'Identity'");
            Assert.IsTrue(File.Exists(Output));
            Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(Output), "init-systemadmin.sql")));
        }

        [DataTestMethod]
        [DataRow("--generate-permissions")]
        [DataRow("GeneratePermissions")]
        public async Task PermissionsThatAreAskedForNeedTheSecurityModel(string option)
        {
            Assert.AreEqual(1, await RunAsync(Manifest, option, "true"));

            StringAssert.Contains(_console.Error.ToString(), "no entity 'Identity'");
            Assert.IsFalse(File.Exists(Output));
        }

        [TestMethod]
        public async Task AMissingManifestIsSaid()
        {
            Assert.AreEqual(1, await InvokeAsync());

            StringAssert.Contains(_console.Error.ToString(), "manifest.g.json");
        }

        private string Output => Path.Combine(_folder, "dbinit", "init.sql");

        private async Task<string> GenerateAsync(string source)
        {
            await RunAsync(Manifest, "--data-source", source, "GeneratePermissions", "false");

            return await File.ReadAllTextAsync(Output);
        }

        private async Task<int> RunAsync(string manifest, params string[] arguments)
        {
            Directory.CreateDirectory(Path.Combine(_folder, "obj"));
            await File.WriteAllTextAsync(Path.Combine(_folder, "obj", "manifest.g.json"), manifest);

            return await InvokeAsync(arguments);
        }

        private Task<int> InvokeAsync(params string[] arguments)
        {
            var parameters = new SQLClientParameterGenerator();
            var command = new SQLCommand(new SQLMigrationGenerator(parameters, new ManifestPermissionGenerator(parameters)));

            return new Parser(command).InvokeAsync([_folder, "-o", Output, .. arguments], _console);
        }
    }
}
