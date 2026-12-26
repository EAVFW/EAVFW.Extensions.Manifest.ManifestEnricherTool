using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands
{
    
    public class ManifestNewMigrationCommand : Command
    {
        public Argument<string> ProjectPath = new Argument<string>("project-path", "The project path to EAV Model Project");
        public Option<string> SubModelName = new Option<string>("--sub-module-name", "Generate a new sub model with this name");

        private readonly ILogger<ManifestNewMigrationCommand> logger;

        public ManifestNewMigrationCommand(ILogger<ManifestNewMigrationCommand> logger) : base("new-migration", "Create new migration")
        {
            this.logger = logger;



            ProjectPath.SetDefaultValue(".");
            Add(ProjectPath);

            SubModelName.AddAlias("-s");
           
            Add(SubModelName);

            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        }
        private async Task<int> Run(ParseResult parseResult, IConsole console)
        {
           
            

            // Try to find the git repository root from the project path
            var repoRoot = GitRepositoryLocator.FindGitRepositoryRoot(ProjectPath.GetValue(parseResult));
            if (repoRoot == null)
            {
                logger.LogWarning("No Git repository found for the specified project path: {Path}", ProjectPath.GetValue(parseResult));
                // Optionally, you could return here or continue without git features
                return 1;
            }
            using var repo = new Repository(repoRoot);

            if(repo.Diff.Compare<TreeChanges>(new[] { "*manifest*.json" }).Any())
            {

                logger.LogWarning("Please commit or stash your current changes.");
                return 1;
            }

            //TODO run the generate command first.

            var files = Directory.GetFiles(ProjectPath.GetValue(parseResult), "*manifest.g.json", SearchOption.AllDirectories)
                .Where(f=>!f.Replace("\\","/").Contains("/bin/"));

            if (!files.Any() || files.Skip(1).Any())
            {
                logger.LogWarning("The generated Manifest was not found: {Files}", String.Join(",",files));
                return 1;

            }

            var file = files.Single();
            var manifest_gen = JToken.Parse(File.ReadAllText(file));
            var version_gen = manifest_gen.SelectToken("$.version");

            if (!Semver.SemVersion.TryParse(version_gen?.ToString(), Semver.SemVersionStyles.Strict, out var semversion))
            {
                logger.LogWarning("The version '{Version}' in {File} is not a version like 1.0.0. Correct it in manifest.json and make the complete manifest again.", version_gen, file);
                return 1;
            }

            var projectPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), ".."));
            var kept = Path.Combine(projectPath, "manifests", $"manifest.{version_gen}.g.json");

            if (File.Exists(kept))
            {
                logger.LogWarning("Version {Version} is already kept in {File}. Make the complete manifest again, and check the version in manifest.json.", version_gen, kept);
                return 1;
            }

            var newer = ManifestMerger.GetManifestFiles(projectPath)
                .FirstOrDefault(part => File.GetLastWriteTimeUtc(part) > File.GetLastWriteTimeUtc(file));

            if (newer != null)
            {
                logger.LogWarning("{Manifest} is newer than {File}. Make the complete manifest again before you keep it.", newer, file);
                return 1;
            }

            try
            {
                ManifestText.SetVersion(Path.Combine(projectPath, "manifest.json"), semversion.WithPatch(semversion.Patch + 1).ToString());
            }
            catch (InvalidDataException exception)
            {
                logger.LogWarning("{File}: {Reason}", Path.Combine(projectPath, "manifest.json"), exception.Message);
                return 1;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(kept));
            File.Copy(file, kept);

            var name = SubModelName.GetValue(parseResult);
            if (!string.IsNullOrEmpty(name))
            {
                var model = $"{Path.GetDirectoryName(file)}/../manifest.{name.ToLower()}.json";
                File.WriteAllText(model,
                    JToken.FromObject(new { variables = new { sitemaps=new Dictionary<string,object>{ [name] = new { app="", area=name, group=""} } },entities = new { }  }).ToString(Formatting.Indented));

                var csproj = Directory.GetFiles(Path.GetDirectoryName(model),"*.csproj").Single();

                var project = XElement.Load(csproj);

                var extensions = project.Element("ProjectExtensions").Element("VisualStudio").Element("UserProperties");

                extensions.Add(new XAttribute( $"manifest.{name.ToLower()}.json__JsonSchema".Replace(".","_1") ,"manifest.schema.json"));

                var BuildIfChanged = project.Elements("Target").FirstOrDefault(n => n.Attribute("Name")?.Value == "BuildIfChanged");
                var attr = BuildIfChanged.Attribute("Inputs");

                attr.Value = attr.Value + $";$(MSBuildProjectDirectory)/manifest.{name.ToLower()}.json";

                project.Save(csproj);
            }

            logger.LogInformation("Done");
            return 0;
        }
    }
}
