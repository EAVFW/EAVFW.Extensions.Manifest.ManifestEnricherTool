using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ForwardedSettingWrongPrefix : LintRule
{
    public override string Code => "forwarded-setting-wrong-prefix";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Project;

    public override string Title => "A setting that does not reach the app";

    public override string Explanation =>
        "ForwardEnvironmentVariables<Crm_Portal> gives the app the settings of the AppHost whose names begin with " +
        "Crm_Portal__, and takes that part off. In C# the name of a project has _ where the project has a point or a " +
        "dash. A setting with another beginning stays in the AppHost.";

    public override LintExample Example { get; } = new(
        Wrong: """
        {
          "Crm.Portal__EAVFW__Mail": "smtp://localhost"
        }
        """,
        Right: """
        {
          "Crm_Portal__EAVFW__Mail": "smtp://localhost"
        }
        """,
        File: "apps/Crm.AppHost/appsettings.json",
        Others: new Dictionary<string, string>
        {
            ["apps/Crm.AppHost/AppHost.cs"] = """
                var builder = DistributedApplication.CreateBuilder(args);

                builder.AddEAVFWApp<Crm_Portal>("crm-portal", "build-app")
                    .ForwardEnvironmentVariables<Crm_Portal>()
                    .WithPostgreSqlDB(schema: "dbo");
                """,
        });

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var projects = context.Project.AppHostCode
            .SelectMany(file => file.Find(new Regex(@"\.ForwardEnvironmentVariables<\s*(?:Projects\.)?(?<name>\w+)\s*>")))
            .Select(use => use.Match.Groups["name"].Value)
            .Distinct()
            .ToArray();

        return
            from file in context.Project.AppHostSettings
            from setting in FindSettings(file.Json)
            where !projects.Any(project => setting.Name.StartsWith(project + "__", StringComparison.OrdinalIgnoreCase))
            let end = setting.Name.IndexOf("__", StringComparison.Ordinal)
            where end > 0
            let project = projects.FirstOrDefault(project => IsMeant(project, setting.Name[..end]))
            where project != null
            select Report(setting.Position, "",
                $"the setting '{setting.Name}' does not reach the app. ForwardEnvironmentVariables<{project}> passes on only names that begin with '{project}__'.",
                $"Write '{project}__{setting.Name[(end + 2)..]}'.");
    }

    /// <summary>Those at the top of appsettings, and those of each profile in launchSettings.</summary>
    private static IEnumerable<ManifestMember> FindSettings(ManifestNode json) =>
        json.Has("profiles") ? json["profiles"].Objects().SelectMany(profile => profile.Value["environmentVariables"]?.Named ?? []) : json.Named;

    /// <summary>The name of the project with other signs in it, or only its last part.</summary>
    private static bool IsMeant(string project, string written) =>
        Similar.Simplify(project) == Similar.Simplify(written) || project.Contains('_') && project.EndsWith("_" + written, StringComparison.OrdinalIgnoreCase);
}
