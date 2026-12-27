using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool
{
    /// <summary>
    /// Finds what is wrong in a complete manifest, in words for the one who wrote it.
    /// </summary>
    public static class ManifestChecks
    {
        /// <summary>Columns of views and forms that name an attribute the entity does not have.</summary>
        public static IEnumerable<string> FindUnknownColumns(JToken manifest) =>
            FindColumnsWithoutAttribute(manifest).Select(column => column.Text);

        /// <returns>The place in the manifest, such as <c>entities/Order/views/All/columns/Total</c>, what to say, and whether it is in a view.</returns>
        public static IEnumerable<(string Path, string Text, bool IsView)> FindColumnsWithoutAttribute(JToken manifest) =>
            from entity in PropertiesOf(manifest["entities"])
            from kind in new[] { "view", "form" }
            from place in PropertiesOf(Get(entity.Value, $"{kind}s"))
            from column in PropertiesOf(Get(place.Value, "columns"))
            let missing = FindMissing(manifest, entity.Name, column.Name)
            where missing != null
            select ($"entities/{entity.Name}/{kind}s/{place.Name}/columns/{column.Name}",
                $"The {kind} '{place.Name}' of the entity '{entity.Name}' has the column '{column.Name}', but {missing}", kind == "view");

        /// <summary>The name of the table comes from the plural name, unless collectionSchemaName is written out.</summary>
        public static IEnumerable<string> FindEntitiesWithoutTableName(JToken manifest) =>
            from entity in PropertiesOf(manifest["entities"])
            where string.IsNullOrWhiteSpace(Get(entity.Value, "collectionSchemaName")?.ToString())
            select entity.Name;

        public static string DescribeMissingPluralName(string entity) =>
            $"The entity '{entity}' has no pluralName, so its table gets no name. " +
            $"Write \"pluralName\", the name for more than one, on the entity in the manifest, or beside the name in the type \"choices\" it is made from.";

        /// <param name="column">An attribute, or the way to one through lookups: <c>Customer/City</c>.</param>
        private static string FindMissing(JToken manifest, string entity, string column)
        {
            var attributes = GetAttributes(manifest, entity);
            if (attributes.ContainsKey(column))
                return null;

            var steps = column.Split('/', 2);
            if (!attributes.TryGetValue(steps[0], out var lookup))
                return $"the entity '{entity}' has no attribute '{steps[0]}'.{Suggest(attributes.Keys, steps[0])}";

            // A lookup of several kinds has no single entity to look in, so it is taken as it is.
            var target = Get(Get(lookup, "type"), "referenceType")?.ToString();
            return target != null && manifest["entities"][target] is JObject
                ? FindMissing(manifest, target, steps[1])
                : null;
        }

        /// <summary>The attributes of an entity and of those it is built on.</summary>
        private static Dictionary<string, JToken> GetAttributes(JToken manifest, string entity)
        {
            var attributes = new Dictionary<string, JToken>();
            var seen = new HashSet<string>();
            var names = new Queue<string>([entity]);

            while (names.TryDequeue(out var name))
            {
                if (!seen.Add(name) || manifest["entities"][name] is not JObject definition)
                    continue;

                foreach (var attribute in PropertiesOf(definition["attributes"]))
                    attributes.TryAdd(attribute.Name, attribute.Value);

                foreach (var parent in new[] { definition["TPT"], definition["TPC"] }.Where(parent => parent != null))
                    names.Enqueue(parent.ToString());
            }

            return attributes;
        }

        private static string Suggest(IEnumerable<string> names, string wanted)
        {
            var similar = names.FirstOrDefault(name =>
                string.Equals(name.Replace(" ", ""), wanted.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));

            return similar == null ? "" : $" Did you mean '{similar}'?";
        }

        private static JToken Get(JToken token, string name) => (token as JObject)?[name];

        private static IEnumerable<JProperty> PropertiesOf(JToken token) =>
            (token as JObject)?.Properties() ?? [];
    }
}
