using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class FrameworkVersionsDiffer : LintRule
{
    public override string Code => "framework-versions-differ";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Project;

    public override string Title => "Packages of the framework in different versions";

    public override string Explanation =>
        "The packages called EAVFramework belong together and are made at the same time. EAVFrameworkVersion in " +
        "Directory.Build.props is the one place for their version. A package with another version can make other tables " +
        "than the rest of the app expects.";

    public override LintExample Example { get; } = new(
        Wrong: """
        <Project Sdk="Microsoft.NET.Sdk">
          <ItemGroup>
            <PackageReference Include="EAVFramework" Version="5.1.0" />
          </ItemGroup>
        </Project>
        """,
        Right: """
        <Project Sdk="Microsoft.NET.Sdk">
          <ItemGroup>
            <PackageReference Include="EAVFramework" Version="$(EAVFrameworkVersion)" />
          </ItemGroup>
        </Project>
        """,
        File: "src/Crm.Models/Crm.Models.csproj",
        Others: new Dictionary<string, string>
        {
            ["Directory.Build.props"] = """
                <Project>
                  <PropertyGroup>
                    <EAVFrameworkVersion>6.0.0</EAVFrameworkVersion>
                  </PropertyGroup>
                </Project>
                """,
        });

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var version = context.Project.BuildProperties
            ?.Find(new Regex(@"<EAVFrameworkVersion[^>]*>\s*(?<version>[^<$\s]+)\s*</")).Select(use => use.Match.Groups["version"].Value).FirstOrDefault();
        if (version == null)
            return [];

        return
            from project in context.Project.ProjectFilesOfDotNet
            from use in project.Find(new Regex(@"<PackageReference\b[^>]*\bInclude=""(?<name>EAVFramework(?:\.[\w.]+)?)""[^>]*\bVersion=""(?<version>[^""$]+)"""))
            let written = use.Match.Groups["version"].Value
            where written != version
            select Report(use.Position, "", $"{use.Match.Groups["name"].Value} is {written}, but EAVFrameworkVersion is {version}. The tool and the app may then make different tables.",
                $"Write Version=\"$(EAVFrameworkVersion)\", and use the version of {CommandTexts.Current.Tool} that belongs to it.");
    }
}
