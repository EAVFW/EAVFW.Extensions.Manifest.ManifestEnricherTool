using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class DatabaseDiffersFromScript : LintRule
{
    public override string Code => "database-differs-from-script";

    public override LintSubject Subject => LintSubject.Project;

    public override string Title => "A script for another database";

    public override string Explanation =>
        "The script eavfw-gen-migrations writes the SQL for the database named by --data-source, and for SQL Server when " +
        "it names none. When the AppHost starts another kind of database, the SQL is of no use there.";

    public override LintExample Example { get; } = new(
        Wrong: """
        {
          "scripts": {
            "eavfw-gen-migrations": "dotnet tool run eavfw-manifest sql ./src/Crm.Models --data-source Sqlite"
          }
        }
        """,
        Right: """
        {
          "scripts": {
            "eavfw-gen-migrations": "dotnet tool run eavfw-manifest sql ./src/Crm.Models --data-source PostgreSql"
          }
        }
        """,
        File: "package.json",
        Others: new Dictionary<string, string>
        {
            ["apps/Crm.AppHost/AppHost.cs"] = """
                var builder = DistributedApplication.CreateBuilder(args);

                builder.AddEAVFWApp<Crm_Portal>("crm-portal", "build-app")
                    .ForwardEnvironmentVariables<Crm_Portal>()
                    .WithPostgreSqlDB(schema: "dbo");
                """,
        });

    private const string Script = "eavfw-gen-migrations";

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var uses = context.Project.AppHostCode
            .SelectMany(file => file.Find(new Regex(@"\.With(?<name>SqlServer|PostgreSql|Sqlite)DB\s*[(<]")))
            .ToArray();
        var package = context.Project.PackageJson;
        var script = package?.Json["scripts"]?[Script];

        // With several kinds nobody can say which one the script is for.
        if (script?.Text == null || !script.Text.Contains(" sql ") || uses.Select(use => use.Match.Groups["name"].Value).Distinct().Count() != 1)
            yield break;

        var used = uses[0].Match.Groups["name"].Value;
        var written = Regex.Match(script.Text, @"--data-source[\s=]+(?<name>\w+)") is { Success: true } option ? option.Groups["name"].Value : "SqlServer";
        if (!written.Equals(used, StringComparison.OrdinalIgnoreCase))
            yield return Report(script, "",
                $"{Script}: the script writes SQL for {written}, but {uses[0].File}:{uses[0].Position.Line} uses {used}.", $"Write --data-source {used} in the script.");
    }
}
