using EAVFramework.DataSources;
using EAVFramework.DataSources.PostgreSql;
using EAVFramework.DataSources.Sqlite;
using EAVFramework.DataSources.SqlServer;
using System.CommandLine;
using System.CommandLine.Parsing;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources
{
    /// <summary>
    /// Chooses the database a command works with.
    /// </summary>
    public class DataSourceOptions
    {
        private const string SqlServer = "SqlServer";
        private const string PostgreSql = "PostgreSql";
        private const string Sqlite = "Sqlite";

        private readonly Option<string> _name = new Option<string>("--data-source", () => SqlServer, "The kind of database")
            .FromAmong(SqlServer, PostgreSql, Sqlite);

        private readonly Option<bool> _caseSensitive = new Option<bool>("--case-sensitive",
            "Keep upper and lower case apart in PostgreSql, as the app does with caseInsensitive: false");

        public void AddTo(Command command)
        {
            command.Add(_name);
            command.Add(_caseSensitive);
            command.AddValidator(Validate);
        }

        public bool IsSqlServer(SymbolResult result) => result.GetValueForOption(_name) == SqlServer;

        public IEAVDataSource GetDataSource(ParseResult result) => result.GetValueForOption(_name) switch
        {
            PostgreSql => new PostgreSqlDataSource(CaseInsensitive: !result.GetValueForOption(_caseSensitive)),
            Sqlite => new SqliteDataSource(),
            _ => SqlServerDataSource.Instance,
        };

        private void Validate(CommandResult command)
        {
            if (command.GetValueForOption(_caseSensitive) && command.GetValueForOption(_name) != PostgreSql)
                command.ErrorMessage = $"--case-sensitive is for --data-source {PostgreSql}.";
        }
    }
}
