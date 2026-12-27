#if NET8_0
#pragma warning disable EF1001 // The history repository of SQL Server is an internal part of EF Core.
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.SqlServer.Migrations.Internal;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources
{
    /// <summary>
    /// Keeps the product version in the scripts for SQL Server, so that the script of a manifest is the same as from
    /// earlier versions of this tool.
    /// </summary>
    public class SqlServerHistory(HistoryRepositoryDependencies dependencies) : SqlServerHistoryRepository(dependencies)
    {
        private const string ProductVersion = "9.0.0";

        public override string GetInsertScript(HistoryRow row) =>
            base.GetInsertScript(new HistoryRow(row.MigrationId, ProductVersion));

        public static void Use(SqlServerDbContextOptionsBuilder sqlServer) =>
            ((IRelationalDbContextOptionsBuilderInfrastructure)sqlServer).OptionsBuilder
                .ReplaceService<IHistoryRepository, SqlServerHistory>();
    }
}
#endif
