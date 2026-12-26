using EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.IO;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands
{
    /// <summary>
    /// Example demonstrating creating a custom device code flow authentication provider and attaching it to the driver.
    /// This is helpful for applications that wish to override the Callback for the Device Code Result implemented by the SqlClient driver.
    /// </summary>
    public class AccessTokenProvider : SqlAuthenticationProvider
    {
        private readonly string token;

        public AccessTokenProvider(string token)
        {
            this.token = token;
        }
        public override async Task<SqlAuthenticationToken> AcquireTokenAsync(SqlAuthenticationParameters parameters)
        {
            
            return new SqlAuthenticationToken(token, DateTime.UtcNow.AddHours(1));
        }

        public override bool IsSupported(SqlAuthenticationMethod authenticationMethod) => authenticationMethod.Equals(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal);

        
    }

    public class SQLUserCommand : Command
    {
        public Option<string> ClientSecret = new Option<string>("--client-secret", "The secret of the application, to sign in to SQL Server with");
        public Option<string> ClientId = new Option<string>("--client-id", "The application in Microsoft Entra, to sign in to SQL Server with");
        public Option<string> Token = new Option<string>("--token", "A token to sign in to SQL Server with");
        public Option<string> Server = new Option<string>("--server", "The SQL Server");
        public Option<string> DatabaseName = new Option<string>("--database-name", "The database on the SQL Server");
        public Option<string> ExternalUserName = new Option<string>("--external-user-name", "The name of the application in Microsoft Entra to give access");
        public Option<string> ExternalUserObjId = new Option<string>("--external-user-objid", "The object id of the application to give access");

        public SQLUserCommand() : base("add-user", "give an application access to an Azure SQL database")
        {
            Server.AddAlias("-S");
            Server.AddAlias("Server");
            Add(Server);

            ClientSecret.AddAlias("ClientSecret");
            Add(ClientSecret);

            ClientId.AddAlias("ClientId");
            Add(ClientId);
            DatabaseName.AddAlias("-d");
            DatabaseName.AddAlias("DatabaseName");
            Add(DatabaseName);

             
            Token.AddAlias("Token");
            Add(Token);
            ExternalUserName.AddAlias("ExternalUserName");
            Add(ExternalUserName);
            ExternalUserObjId.AddAlias("ExternalUserObjId");
            Add(ExternalUserObjId);


            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        }
        private async Task Run(ParseResult arg1, IConsole arg2)
        {
            var clientid = arg1.GetValueForOption(ClientId);
            var clientSecret = arg1.GetValueForOption(ClientSecret);
            var server = arg1.GetValueForOption(Server);
            var database = arg1.GetValueForOption(DatabaseName);
            var token = arg1.GetValueForOption(Token);
            var user = arg1.GetValueForOption(ExternalUserName);
            var userid = arg1.GetValueForOption(ExternalUserObjId);

            if (!string.IsNullOrEmpty(token))
            {
                SqlAuthenticationProvider.SetProvider(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal, new AccessTokenProvider(token));
            }
            // Use your own server, database, app ID, and secret.
            string ConnectionString = $@"Server={server}; Authentication=Active Directory Service Principal;Command Timeout=300; Encrypt=True; Database={database}; User Id={clientid}; Password={clientSecret}";
            //var files = new[] { @"C:\dev\MedlemsCentralen\obj\dbinit\init.sql", @"C:\dev\MedlemsCentralen\obj\dbinit\init-systemadmin.sql" };
          
            using (SqlConnection conn = new SqlConnection(ConnectionString))
            {
                // var sid = "0x";// + string.Format("{0:X2}", Guid.Parse("3438c38d-c721-4373-943c-69b0dfe25462"));
                var sid = "0x";
                foreach (var @byte in Guid.Parse(userid).ToByteArray())
                {
                    sid += string.Format("{0:X2}", @byte);
                }
               

                await conn.OpenAsync();

                var cmd = conn.CreateCommand();

              

                cmd.CommandText = $@"IF NOT EXISTS(SELECT 1 FROM sys.database_principals WHERE name ='{user}')
                                     BEGIN
                                        CREATE USER [{user}] WITH DEFAULT_SCHEMA=[dbo], SID = {sid}, TYPE = E;
                                     END
                                     IF IS_ROLEMEMBER('db_owner','{user}') = 0
                                     BEGIN
                                        ALTER ROLE db_owner ADD MEMBER [{user}]
                                     END
                                     GRANT CONTROL ON DATABASE::[{database}] TO [{user}];";
                                     

                var r = await cmd.ExecuteNonQueryAsync();
                Console.WriteLine("Rows changed: " + r);
            }
        }
            
    }
    public class SQLApplyCommand : Command
    {
        public Option<string> ClientSecret = new Option<string>("--client-secret", "The secret of the application, to sign in to SQL Server with");
        public Option<string> ClientId = new Option<string>("--client-id", "The application in Microsoft Entra, to sign in to SQL Server with");
        public Option<string> Token = new Option<string>("--token", "A token to sign in to SQL Server with");
        public Option<string> Server = new Option<string>("--server", "The SQL Server");
        public Option<string> DatabaseName = new Option<string>("--database-name", "The database on the SQL Server");
        public Option<string> Query = new Option<string>("--query", "A query to run last. The first value of the answer is shown");

        public Option<string[]> Replacements = new Option<string[]>("--values", "Name=value, one or more. Each takes the place of $(Name) in the scripts");
        public Option<string[]> Files = new Option<string[]>("--files", "The scripts, in the order to run them");

        public DataSourceOptions DataSource = new DataSourceOptions();
        public Option<string> ConnectionString = new Option<string>("--connection-string", "The database, for other sources than SQL Server");
        public Option<string> Project = new Option<string>("--project", "The path to an EAV Model Project to upgrade the database to before the files run, for other sources than SQL Server");

        public SQLApplyCommand() : base("apply", "run scripts on a database")
        {
            Server.AddAlias("-S");
            Server.AddAlias("Server");
            Add(Server);

            ClientSecret.AddAlias("ClientSecret");
            Add(ClientSecret);

            ClientId.AddAlias("ClientId");
            Add(ClientId);

            DatabaseName.AddAlias("-d");
            DatabaseName.AddAlias("DatabaseName");
            Add(DatabaseName);

            Replacements.AddAlias("-v");
            Replacements.AddAlias("Values");
            Add(Replacements);
            Replacements.AllowMultipleArgumentsPerToken = true;

            Query.AddAlias("-Q");
            Query.AddAlias("Query");
            Add(Query);

            Files.AddAlias("-i");
            Files.AddAlias("Files");
            Add(Files);
            Token.AddAlias("Token");
            Add(Token);

            Files.AllowMultipleArgumentsPerToken = true;

            DataSource.AddTo(this);
            Add(ConnectionString);
            Add(Project);
            AddValidator(ValidateDataSource);

            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        }

        private void ValidateDataSource(CommandResult command)
        {
            var isSqlServer = DataSource.IsSqlServer(command);
            var hasConnectionString = command.FindResultFor(ConnectionString) != null;

            if (isSqlServer && (hasConnectionString || command.FindResultFor(Project) != null))
                command.ErrorMessage = "SQL Server is reached with -S and -d. --connection-string and --project are for the other data sources.";
            else if (!isSqlServer && !hasConnectionString)
                command.ErrorMessage = "--connection-string is required for this data source.";
        }

        private async Task<int> Run(ParseResult arg1, IConsole arg2)
        {
            if (arg1.GetValueForOption(ConnectionString) != null)
                return await RunDataSource(arg1, arg2);

            await RunSqlServer(arg1, arg2);
            return 0;
        }

        private async Task<int> RunDataSource(ParseResult arg1, IConsole arg2)
        {
            var project = arg1.GetValueForOption(Project) is string path ? new ManifestProject(path) : null;
            if (project?.FindProblems() is { Count: > 0 } problems)
            {
                arg2.Error.WriteLine(string.Join(Environment.NewLine, problems));
                return 1;
            }

            var applier = new DataSourceApplier(DataSource.GetDataSource(arg1), arg1.GetValueForOption(ConnectionString));
            var values = ExtractReplacemets(arg1.GetValueForOption(Replacements) ?? []);
            var scriptValues = new ScriptValues(values);

            if (project != null)
                await applier.MigrateAsync(project, values.GetValueOrDefault("DBSchema", "dbo"));

            await applier.RunAsync(arg1.GetValueForOption(Files) ?? [], scriptValues);

            if (arg1.GetValueForOption(Query) is string query && !string.IsNullOrWhiteSpace(query))
                arg2.WriteLine("Result: " + await applier.QueryAsync(query));

            return 0;
        }

        private async Task RunSqlServer(ParseResult arg1, IConsole arg2)
        {
            var clientid = arg1.GetValueForOption(ClientId);
            var clientSecret = arg1.GetValueForOption(ClientSecret);
            var server = arg1.GetValueForOption(Server);
            var database = arg1.GetValueForOption(DatabaseName);
            var token = arg1.GetValueForOption(Token);

            var files = arg1.GetValueForOption(Files);
            var _replacements = arg1.GetValueForOption(Replacements);

            if (!string.IsNullOrEmpty(token))
            {
                SqlAuthenticationProvider.SetProvider(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal, new AccessTokenProvider(token));
            }
            // Use your own server, database, app ID, and secret.
            string ConnectionString =
                !string.IsNullOrEmpty(token + clientid + clientSecret) ?
                $@"Server={server}; Authentication=Active Directory Service Principal;Command Timeout=300; Encrypt=True; Database={database}; User Id={clientid}; Password={clientSecret}" :
                $@"Server={server}; Authentication=Active Directory Device Code Flow;Command Timeout=300; Encrypt=True; Database={database};Connect Timeout=180;";
            //var files = new[] { @"C:\dev\MedlemsCentralen\obj\dbinit\init.sql", @"C:\dev\MedlemsCentralen\obj\dbinit\init-systemadmin.sql" };

            Dictionary<string, string> replacements = ExtractReplacemets(_replacements);

            using (SqlConnection conn = new SqlConnection(ConnectionString))
            {

                await conn.OpenAsync();
                foreach (var file in files)
                {
                    var cmdText = File.ReadAllText(file);
                    foreach (var r in replacements)
                    {
                        cmdText = cmdText.Replace($"$({r.Key})", r.Value);
                    }


                    var stack = new Stack<SqlTransaction>();

                    //  await ExecuteSQL(conn, "BEGIN TRANSACTION");

                    foreach (var sql in cmdText.Split("GO")
                        .Where(s=>!string.IsNullOrEmpty(s)))
                    {

                        if(string.Equals( sql , "BEGIN TRANSACTION;", StringComparison.OrdinalIgnoreCase)){
                            stack.Push(conn.BeginTransaction());
                            continue;
                        }

                        if (string.Equals(sql, "COMMIT;", StringComparison.OrdinalIgnoreCase))
                        {
                            stack.Pop().Commit();
                            
                            continue;
                        }

                        using var cmd = conn.CreateCommand();

                        cmd.CommandText = sql.Trim();
                       

                        if (!string.IsNullOrEmpty(cmd.CommandText))
                        {
                            //Console.WriteLine("Executing: " + cmd.CommandText);
                            var r = await cmd.ExecuteNonQueryAsync();
                            Console.WriteLine("Rows changed: " + r);
                        }
                    }






                }

                if(arg1.GetValueForOption(Query) is string query && !string.IsNullOrEmpty(query))
                {
                    using var cmd = conn.CreateCommand();

                    cmd.CommandText = query.Trim();

                    var r = await cmd.ExecuteScalarAsync();
                    Console.WriteLine("Result: " + r);
                }
            }
        }

        private static Dictionary<string, string> ExtractReplacemets(string[] _replacements)
        {
            try
            {
                return _replacements.ToDictionary(k => k.Substring(0, k.IndexOf('=')), v => v.Substring(v.IndexOf('=') + 1));
            }catch(Exception ex)
            {
                Console.WriteLine(string.Join("\n", _replacements));
                throw;
            }
        }

        private static async Task ExecuteSQL(SqlConnection conn, string sql)
        {
            using var cmd = conn.CreateCommand();

            cmd.CommandText = sql;
            var r = await cmd.ExecuteNonQueryAsync();
        }
    }
}
