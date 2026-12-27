using EAVFramework;
using EAVFramework.DataSources;
using EAVFramework.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using Semver;
using System.Collections.Generic;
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

        private string Generated => Path.Combine(path, "obj", "manifest.g.json");

        /// <summary>What keeps the manifests from becoming tables, for the one who wrote them.</summary>
        public IReadOnlyList<string> FindProblems()
        {
            if (!File.Exists(Generated))
                return [$"There is no '{Generated}'. Make the complete manifest first, with --path."];

            var inEarlier =
                from file in GetEarlierVersions()
                from entity in ManifestChecks.FindEntitiesWithoutTableName(Read(file))
                select $"The entity '{entity}' in '{file}' has no collectionSchemaName, so its table gets no name. Write one in that file.";

            return ManifestChecks.FindEntitiesWithoutTableName(Read(Generated))
                .Select(ManifestChecks.DescribeMissingPluralName)
                .Concat(inEarlier)
                .ToArray();
        }

        public bool HasEntity(string name) => Read(Generated)["entities"]?[name] != null;

        private IEnumerable<string> GetEarlierVersions()
        {
            var folder = Path.Combine(path, "manifests");
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "manifest.*.g.json") : [];
        }

        private JToken[] ReadManifests()
        {
            return GetEarlierVersions()
                .Select(Read)
                .OrderByDescending(manifest => SemVersion.Parse((string)manifest["version"], SemVersionStyles.Strict),
                    SemVersion.SortOrderComparer)
                .Prepend(Read(Generated))
                .ToArray();
        }

        private static JToken Read(string file) => JToken.Parse(File.ReadAllText(file));
    }
}
