using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources
{
    /// <summary>
    /// Brings a database up to a manifest and runs scripts on it, through the data source.
    /// </summary>
    public class DataSourceApplier(IEAVDataSource dataSource, string connectionString)
    {
        /// <summary>Creates the database unless it exists, and upgrades it to the latest manifest of the project.</summary>
        public async Task MigrateAsync(ManifestProject project, string schema)
        {
            await CreateAsync();

            using var context = project.CreateContext(dataSource, connectionString, schema);
            await dataSource.Schema.MigrateAsync(context, NullLogger.Instance);
        }

        private async Task CreateAsync()
        {
            using var context = OpenContext();
            var creator = context.GetService<IRelationalDatabaseCreator>();

            if (!await creator.ExistsAsync())
                await creator.CreateAsync();
        }

        public async Task RunAsync(IEnumerable<string> files, ScriptValues values)
        {
            using var context = OpenContext();
            var timeout = GetCommandTimeout(context.Database.GetDbConnection());

            foreach (var file in files)
            {
                var script = values.InsertInto(await File.ReadAllTextAsync(file));
                await MigrationScriptRunner.RunAsync(context, dataSource.Schema.SplitScript(script), NullLogger.Instance, timeout);
            }
        }

        public async Task<object> QueryAsync(string query)
        {
            using var context = OpenContext();
            var connection = context.Database.GetDbConnection();
            await connection.OpenAsync();

            using var command = connection.CreateCommand();
            command.CommandText = query;
            command.CommandTimeout = GetCommandTimeout(connection) ?? command.CommandTimeout;

            return await command.ExecuteScalarAsync();
        }

        /// <summary>
        /// No limit, so that a script takes the time it needs, or null when the connection string has a limit of its own.
        /// </summary>
        private int? GetCommandTimeout(DbConnection connection)
        {
            var settings = DbProviderFactories.GetFactory(connection).CreateConnectionStringBuilder();
            settings.ConnectionString = connectionString;

            return settings.ShouldSerialize("Command Timeout") ? null : 0;
        }

        private DbContext OpenContext()
        {
            var options = new DbContextOptionsBuilder<DbContext>();
            dataSource.Configure(options, connectionString, schema: null);

            // This context has no manifest, so the model is kept the way EF Core does it itself.
            options.ReplaceService<IModelCacheKeyFactory, ModelCacheKeyFactory>();

            return new DbContext(options.Options);
        }
    }
}
