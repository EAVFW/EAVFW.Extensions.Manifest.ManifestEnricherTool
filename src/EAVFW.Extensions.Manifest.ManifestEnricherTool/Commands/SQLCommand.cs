using EAVFramework;
using EAVFramework.DataSources;
using EAVFramework.DataSources.SqlServer;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources;
using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Sprache;
using System;
using System.CommandLine;
using System.CommandLine.IO;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands
{
   
    public class SQLCommand : Command
    {
        /// <summary>The script of permissions is made for a manifest with this entity.</summary>
        private const string IdentityEntity = "Identity";

        private readonly SQLMigrationGenerator generator;
        public Argument<string> ProjectPath = new Argument<string>("ProjectPath", "The project path to EAV Model Project");
        public Option<string> OutputFile = new Option<string>("--output-file", "The output sql script for database migrations");

        public Option<bool> ShouldGeneratePermissions = new Option<bool>("--generate-permissions", "Also write init-systemadmin.sql, with the permissions of each entity and the first administrator");
        public Option<string> SystemUserEntity = new Option<string>("--system-user-entity", "The system user entity used to populate a system administrator account");
        public DataSourceOptions DataSource = new DataSourceOptions();

        public SQLCommand(SQLMigrationGenerator generator) : base("sql", "generate sql files")
        {
            ProjectPath.SetDefaultValue(".");
            Add(ProjectPath);
        

            OutputFile.AddAlias("-o");
            OutputFile.AddAlias("OutputFile");
            OutputFile.SetDefaultValue("obj/dbinit/init.sql");
            Add(OutputFile);


            ShouldGeneratePermissions.AddAlias("GeneratePermissions");
            ShouldGeneratePermissions.SetDefaultValue(true);
            Add(ShouldGeneratePermissions);

            SystemUserEntity.AddAlias("SystemUserEntity");
            SystemUserEntity.SetDefaultValue("SystemUsers");
            Add(SystemUserEntity);

            DataSource.AddTo(this);

            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
            
            Add(new SQLApplyCommand());
            Add(new SQLUserCommand());
            
           
            this.generator = generator;
        }
        private async Task<int> Run(ParseResult parseResult, IConsole console)
        {
            var projectPath = parseResult.GetValueForArgument(ProjectPath);
            var outputFile = parseResult.GetValueForOption(OutputFile);
            var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputFile));

            var project = new ManifestProject(projectPath);
            if (project.FindProblems() is { Count: > 0 } problems)
            {
                console.Error.WriteLine(string.Join(Environment.NewLine, problems));
                return 1;
            }

            var permissions = parseResult.GetValueForOption(ShouldGeneratePermissions);
            if (permissions && !project.HasEntity(IdentityEntity))
            {
                var reason = $"The manifest has no entity '{IdentityEntity}', which comes with EAVFW.Extensions.SecurityModel";

                if (parseResult.FindResultFor(ShouldGeneratePermissions) is { IsImplicit: false })
                {
                    console.Error.WriteLine($"{reason}. The script of permissions cannot be made without it.");
                    return 1;
                }

                console.WriteLine($"{reason}. The script of permissions, init-systemadmin.sql, is left out.");
                permissions = false;
            }

            var result = await GenerateAsync(DataSource.GetDataSource(parseResult), projectPath,
                permissions, parseResult.GetValueForOption(SystemUserEntity));
            Directory.CreateDirectory(outputDirectory);
            await File.WriteAllTextAsync(outputFile, result.SQL);
            console.WriteLine("Written: " + Path.GetFullPath(outputFile));

            if (result.Permissions != null)
            {
                await File.WriteAllTextAsync($"{outputDirectory}/init-systemadmin.sql", result.Permissions);
            }

            return 0;
                
        }

        private Task<MigrationResult> GenerateAsync(IEAVDataSource dataSource, string projectPath, bool permissions, string systemUserEntity) =>
            dataSource is SqlServerDataSource
                ? generator.GenerateSQL(projectPath, permissions, systemUserEntity, ConfigureSqlServer)
                : generator.GenerateSQL(dataSource, projectPath, permissions, systemUserEntity);

        private static void ConfigureSqlServer(SqlServerDbContextOptionsBuilder sqlServer)
        {
            sqlServer.UseNetTopologySuite();
#if NET8_0
            SqlServerHistory.Use(sqlServer);
#endif
        }
    }
}
