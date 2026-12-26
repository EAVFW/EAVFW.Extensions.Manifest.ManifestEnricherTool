using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using System;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.DataSources
{
    /// <summary>
    /// Runs scripts through the command. PostgreSQL uses the server in the environment variable
    /// <c>ConnectionStrings__PostgreSql</c>. Without it the test is skipped, or fails when PostgreSql is listed in
    /// <c>EAV_CONFORMANCE_REQUIRE</c>.
    /// </summary>
    [TestClass]
    public class DataSourceApplierTests
    {
        private const string UserGuid = "a1b2c3d4-0000-4000-8000-00000000abcd";

        private string _folder;

        [TestInitialize]
        public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("eavfw-").FullName;

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

        [TestMethod]
        public async Task SqliteKeepsTheValuesAsTheyWereWritten()
        {
            var connectionString = $"Data Source={Path.Combine(_folder, "app.db")};Pooling=False";

            await ApplyAsync("Sqlite", connectionString, UserGuid);

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = ReadBack;
            Assert.AreEqual(Expected, await command.ExecuteScalarAsync());
        }

        [TestMethod]
        public async Task PostgreSqlKeepsTheValuesAsTheyWereWritten()
        {
            await using var database = await PostgreSqlDatabase.CreateAsync();

            await ApplyAsync("PostgreSql", database.ConnectionString, UserGuid);

            await using var source = NpgsqlDataSource.Create(database.ConnectionString);
            Assert.AreEqual(Expected, await source.CreateCommand(ReadBack).ExecuteScalarAsync());
        }

        [TestMethod]
        public async Task AScriptTakesTheTimeItNeeds()
        {
            await using var database = await PostgreSqlDatabase.CreateAsync();

            // Longer than the 30 seconds that are the limit of the driver.
            await RunAsync("PostgreSql", database.ConnectionString, "SELECT pg_sleep(32); CREATE TABLE done (id int);");

            await using var source = NpgsqlDataSource.Create(database.ConnectionString);
            Assert.AreEqual(0L, await source.CreateCommand("SELECT count(*) FROM done").ExecuteScalarAsync());
        }

        [DataTestMethod]
        [DataRow("Command Timeout=1")]
        [DataRow("CommandTimeout=1")]
        public async Task AScriptOnPostgreSqlKeepsTheLimitOfTheConnectionString(string limit)
        {
            await using var database = await PostgreSqlDatabase.CreateAsync();

            var exception = await Assert.ThrowsExceptionAsync<NpgsqlException>(() =>
                RunAsync("PostgreSql", $"{database.ConnectionString};{limit}", "SELECT pg_sleep(10)"));

            Assert.IsInstanceOfType(exception.InnerException, typeof(TimeoutException));
        }

        [DataTestMethod]
        [DataRow("Command Timeout=1")]
        [DataRow("Default Timeout=1")]
        public async Task AScriptOnSqliteKeepsTheLimitOfTheConnectionString(string limit)
        {
            var connectionString = $"Data Source={Path.Combine(_folder, "app.db")};Pooling=False";
            await using var other = new SqliteConnection(connectionString);
            await other.OpenAsync();
            await using var writing = other.BeginTransaction();

            var script = RunAsync("Sqlite", $"{connectionString};{limit}", "CREATE TABLE done (id int);");

            Assert.AreSame(script, await Task.WhenAny(script, Task.Delay(TimeSpan.FromSeconds(10))));
            var exception = await Assert.ThrowsExceptionAsync<SqliteException>(() => script);
            Assert.AreEqual(5, exception.SqliteErrorCode, "The database is locked.");
        }

        [TestMethod]
        public async Task AnIdThatIsNoIdIsRefusedByName()
        {
            var database = Path.Combine(_folder, "app.db");

            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(() =>
                ApplyAsync("Sqlite", $"Data Source={database};Pooling=False", "not-an-id"));

            StringAssert.Contains(exception.Message, "UserGuid");
            Assert.IsFalse(File.Exists(database));
        }

        [TestMethod]
        public async Task OnlyTheVersionsInTheFolderManifestsAreRead()
        {
            const string manifest = """
                {
                  "version": "1.0.VERSION",
                  "entities": {
                    "Party": {
                      "schemaName": "Party", "logicalName": "party", "pluralName": "Parties", "collectionSchemaName": "Parties",
                      "attributes": {
                        "Id": { "schemaName": "Id", "logicalName": "id", "isPrimaryKey": true, "type": { "type": "guid" } }
                      }
                    }
                  }
                }
                """;
            Directory.CreateDirectory(Path.Combine(_folder, "obj"));
            Directory.CreateDirectory(Path.Combine(_folder, "manifests"));
            await File.WriteAllTextAsync(Path.Combine(_folder, "obj", "manifest.g.json"), manifest.Replace("VERSION", "1"));
            await File.WriteAllTextAsync(Path.Combine(_folder, "manifests", "manifest.1.0.0.g.json"), manifest.Replace("VERSION", "0"));
            await File.WriteAllTextAsync(Path.Combine(_folder, "manifests", ".gitkeep"), "");
            var connectionString = $"Data Source={Path.Combine(_folder, "app.db")};Pooling=False";

            await new Parser(new SQLApplyCommand()).InvokeAsync([
                "--data-source", "Sqlite", "--connection-string", connectionString, "--project", _folder,
            ]);

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT count(*) FROM __MigrationsHistory";
            Assert.AreEqual(2L, await command.ExecuteScalarAsync());
        }

        private const string ReadBack = "SELECT id || '|' || name || '|' || email || '|' || principal || '|' || other FROM people";

        private static string Expected => $"{UserGuid.ToUpperInvariant()}|Ann O'Neil|ann.o'neil@example.test|AnnO'Neil|1 + 1";

        private Task ApplyAsync(string source, string connectionString, string userGuid) =>
            RunAsync(source, connectionString,
                "CREATE TABLE people (id text, name text, email text, principal text, other text);\n" +
                "INSERT INTO people VALUES ('$(UserGuid)', '$(UserName)', '$(UserEmail)', '$(UserPrincipalName)', '$(Other)');\n",
                "-v", $"UserGuid={userGuid}", "UserName=Ann O'Neil", "UserEmail=ann.o'neil@example.test",
                "UserPrincipalName=AnnO'Neil", "Other=1 + 1");

        private async Task RunAsync(string source, string connectionString, string sql, params string[] values)
        {
            var script = Path.Combine(_folder, "init.sql");
            await File.WriteAllTextAsync(script, sql);

            await new Parser(new SQLApplyCommand()).InvokeAsync([
                "--data-source", source, "--connection-string", connectionString, "-i", script, .. values,
            ]);
        }

        /// <summary>A database of its own on the server of the test run.</summary>
        private sealed class PostgreSqlDatabase(NpgsqlDataSource administrator, string name, string connectionString) : IAsyncDisposable
        {
            public string ConnectionString => connectionString;

            public static async Task<PostgreSqlDatabase> CreateAsync()
            {
                var server = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql");
                if (string.IsNullOrEmpty(server))
                    ReportMissing("PostgreSql", "Set ConnectionStrings__PostgreSql to a server where databases can be created.");

                var name = $"eavfw_{Guid.NewGuid():N}";
                var administrator = NpgsqlDataSource.Create(server);
                await administrator.CreateCommand($"CREATE DATABASE {name}").ExecuteNonQueryAsync();

                return new PostgreSqlDatabase(administrator, name,
                    new NpgsqlConnectionStringBuilder(server) { Database = name, Pooling = false }.ConnectionString);
            }

            public async ValueTask DisposeAsync()
            {
                await administrator.CreateCommand($"DROP DATABASE {name} WITH (FORCE)").ExecuteNonQueryAsync();
                await administrator.DisposeAsync();
            }

            private static void ReportMissing(string source, string message)
            {
                var required = (Environment.GetEnvironmentVariable("EAV_CONFORMANCE_REQUIRE") ?? "")
                    .Split(',', StringSplitOptions.TrimEntries);

                if (required.Contains(source, StringComparer.OrdinalIgnoreCase))
                    Assert.Fail(message);
                Assert.Inconclusive(message);
            }
        }
    }
}
