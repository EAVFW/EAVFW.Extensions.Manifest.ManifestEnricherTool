using EAVFramework;
using EAVFramework.DataSources;
using EAVFramework.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using Semver;
using System.IO;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources
{
    /// <summary>
    /// The generated manifest of a model project and its earlier versions.
    /// </summary>
    public class ManifestProject(string path)
    {
        private const string Namespace = "EAVFW.Extensions.Manifest";

        public DynamicContext CreateContext(IEAVDataSource dataSource, string connectionString, string schema)
        {
            var options = new DbContextOptionsBuilder<DynamicContext>();
            dataSource.Configure(options, connectionString, schema);

            var manager = new MigrationManager(NullLogger<MigrationManager>.Instance, Options.Create(new MigrationManagerOptions
            {
                SkipValidateSchemaNameForRemoteTypes = true,
                Schema = schema,
                Namespace = Namespace,
            }), new DynamicCodeServiceFactory());

            return new DynamicContext(options.Options, Options.Create(new DynamicContextOptions
            {
                Manifests = ReadManifests(),
                Schema = schema,
                EnableDynamicMigrations = true,
                Namespace = Namespace,
            }), manager, NullLogger<DynamicContext>.Instance);
        }

        private JToken[] ReadManifests()
        {
            var earlier = Path.Combine(path, "manifests");
            var files = Directory.Exists(earlier) ? Directory.EnumerateFiles(earlier) : [];

            return files
                .Select(Read)
                .OrderByDescending(manifest => SemVersion.Parse((string)manifest["version"], SemVersionStyles.Strict),
                    SemVersion.SortOrderComparer)
                .Prepend(Read(Path.Combine(path, "obj", "manifest.g.json")))
                .ToArray();
        }

        private static JToken Read(string file) => JToken.Parse(File.ReadAllText(file));
    }
}
