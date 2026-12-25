using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;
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

        private async Task<string> GenerateAsync(string source)
        {
            Directory.CreateDirectory(Path.Combine(_folder, "obj"));
            await File.WriteAllTextAsync(Path.Combine(_folder, "obj", "manifest.g.json"), Manifest);
            var output = Path.Combine(_folder, "dbinit", "init.sql");

            var parameters = new SQLClientParameterGenerator();
            var command = new SQLCommand(new SQLMigrationGenerator(parameters, new ManifestPermissionGenerator(parameters)));
            await new Parser(command).InvokeAsync([_folder, "--data-source", source, "GeneratePermissions", "false", "-o", output]);

            return await File.ReadAllTextAsync(output);
        }
    }
}
