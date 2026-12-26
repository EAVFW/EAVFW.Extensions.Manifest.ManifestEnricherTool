using LibGit2Sharp;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using Semver;
using System;
using System.CommandLine;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands
{

    public class ManifestFixMigrationCommand : Command
    {
        public Option<string> ProjectPath = new Option<string>("--project-path", "The project path to EAV Model Project");
        public Option<string> VersionToFix = new Option<string>("--migration-version", "The version to fix, such as 1.0.1");
        public Option<string> ConnectionString = new Option<string>("--connection-string", "The SQL Server database that has the history");
        public Option<string> DatabaseName = new Option<string>("--database", "The name of the database, when there is no connection string");
        public Option<string> SchemaName = new Option<string>("--schema", "The schema of the app");
        public Option<string> Prefix = new Option<string>("--prefix", "The start of the names in the history. The schema when left out");

        private readonly ILogger<ManifestFixMigrationCommand> logger;

        public ManifestFixMigrationCommand(ILogger<ManifestFixMigrationCommand> logger) : base("fix-migration", "Fix migration")
        {
            this.logger = logger;

            ProjectPath.SetDefaultValue(".");
            VersionToFix.AddAlias("-v");
            VersionToFix.IsRequired = true;
            SchemaName.SetDefaultValue("dbo");

            Add(ProjectPath);
            Add(VersionToFix);
            Add(DatabaseName);
            Add(ConnectionString);
            Add(Prefix);
            Add(SchemaName);

            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        }

        /// <summary>Checks everything first: a run that stops has changed neither the files nor the database.</summary>
        private async Task<int> Run(ParseResult parseResult, IConsole console)
        {
            var projectPath = ProjectPath.GetValue(parseResult);
            var schema = SchemaName.GetValue(parseResult);
            var prefix = Prefix.GetValue(parseResult) ?? schema;
            var database = DatabaseName.GetValue(parseResult);

            if (!SemVersion.TryParse(VersionToFix.GetValue(parseResult), SemVersionStyles.Strict, out var versionToFix))
            {
                logger.LogWarning("The version '{Version}' is not a version like 1.0.0.", VersionToFix.GetValue(parseResult));
                return 1;
            }

            if (string.IsNullOrEmpty(ConnectionString.GetValue(parseResult)) && string.IsNullOrEmpty(database))
            {
                logger.LogWarning("Give the database that has the history, with --connection-string or --database.");
                return 1;
            }

            var gitfolder = GitRepositoryLocator.FindGitRepositoryRoot(projectPath);
            if (gitfolder == null)
            {
                logger.LogWarning("No Git repository found for the specified project path: {Path}", projectPath);
                return 1;
            }

            using var repo = new Repository(gitfolder);

            if (repo.Diff.Compare<TreeChanges>(new[] { "*manifest*.json" }).Any())
            {
                logger.LogWarning("Please commit or stash your current changes.");
                return 1;
            }

            //TODO run the generate command first.

            var files = Directory.GetFiles(projectPath, "*manifest.json", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f).ToLower() == "manifest.json")
                .Where(f => !f.Replace("\\", "/").Contains("/bin/"))
                .ToArray();

            if (files.Length != 1)
            {
                logger.LogWarning("One manifest.json is expected in {Path}, but there are {Count}: {Files}", projectPath, files.Length, String.Join(",", files));
                return 1;
            }

            var file = files[0];
            var manifest = JToken.Parse(File.ReadAllText(file));

            if (!SemVersion.TryParse(manifest.SelectToken("$.version")?.ToString(), SemVersionStyles.Strict, out var manifestVersion))
            {
                logger.LogWarning("The version '{Version}' in {File} is not a version like 1.0.0.", manifest.SelectToken("$.version"), file);
                return 1;
            }

            var manifestNewVersion = manifestVersion.WithPatch(manifestVersion.Patch + 1);
            var newVersion = versionToFix.WithPatch(versionToFix.Patch + 1);
            var fileToChange = $"{Path.GetDirectoryName(file)}/manifests/manifest.{versionToFix}.g.json";
            var fileToChangeNewPath = $"{Path.GetDirectoryName(file)}/manifests/manifest.{newVersion}.g.json";

            if (!File.Exists(fileToChange))
            {
                logger.LogWarning("Version {Version} is not kept: there is no {File}.", versionToFix, fileToChange);
                return 1;
            }

            if (File.Exists(fileToChangeNewPath))
            {
                logger.LogWarning("Version {Version} cannot become {NewVersion}: there is a {File} already.", versionToFix, newVersion, fileToChangeNewPath);
                return 1;
            }

            var connectionstring = ConnectionString.GetValue(parseResult) ?? $"Server=127.0.0.1; Initial Catalog={database}; User ID=sa; Password=Bigs3cRet; TrustServerCertificate=True";

            console.WriteLine($"History: [{schema}].[__MigrationsHistory], where {versionToFix} is '{migrationName(versionToFix)}'");

            try
            {
                using var conn = new SqlConnection(connectionstring);
                await conn.OpenAsync();
                using var transaction = conn.BeginTransaction();

                console.WriteLine("Rows changed: " + await rename(manifestVersion, manifestNewVersion));

                var changed = await rename(versionToFix, newVersion);
                console.WriteLine("Rows changed: " + changed);

                if (changed == 0)
                {
                    logger.LogWarning("The history has no '{Name}', so nothing is changed. Check --schema and --prefix.", migrationName(versionToFix));
                    return 1;
                }

                ManifestText.SetVersion(file, manifestNewVersion.ToString());

                File.Move(fileToChange, fileToChangeNewPath);
                var t = JToken.Parse(File.ReadAllText(fileToChangeNewPath));
                t.SelectToken("$.version").Replace(newVersion.ToString());
                File.WriteAllText(fileToChangeNewPath, t.ToString());

                transaction.Commit();

                async Task<int> rename(SemVersion from, SemVersion to)
                {
                    using var cmd = conn.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = $"UPDATE [{schema}].[__MigrationsHistory] SET MigrationId = @to WHERE MigrationId = @from";
                    cmd.Parameters.AddWithValue("@from", migrationName(from));
                    cmd.Parameters.AddWithValue("@to", migrationName(to));

                    return await cmd.ExecuteNonQueryAsync();
                }
            }
            catch (Exception exception) when (exception is SqlException or ArgumentException)
            {
                logger.LogWarning("The history could not be changed: {Reason}", exception.Message);
                return 1;
            }

            logger.LogInformation("Done");
            return 0;

            string migrationName(SemVersion version) => $"{prefix}_{version.ToString().Replace(".", "_")}";
        }
    }
}
