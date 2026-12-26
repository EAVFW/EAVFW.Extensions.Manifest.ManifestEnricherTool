using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>
/// Makes the JSON schema that helps in an editor from <see cref="ManifestKeys"/>. It offers keys and words and tells what they mean.
/// It does not refuse a key it does not know, as extensions have keys of their own. The rule <c>unknown-key</c> tells about those.
/// </summary>
public static class JsonSchemaWriter
{
    /// <summary>The one name beside the manifest that the generation does not take as a part of it.</summary>
    public const string FileName = "manifest.schema.json";

    public static string Write()
    {
        var definitions = new SortedDictionary<string, JObject>(System.StringComparer.Ordinal);
        Define(ManifestKeys.Manifest, definitions);

        return new JObject
        {
            ["$schema"] = "http://json-schema.org/draft-07/schema#",
            ["title"] = "EAVFW manifest",
            ["$comment"] = "Made by 'eavfw-manifest lint --write-schema'. Do not change it by hand.",
            ["$ref"] = $"#/definitions/{ManifestKeys.Manifest.Name}",
            ["definitions"] = new JObject(definitions.Select(definition => new JProperty(definition.Key, definition.Value))),
        }.ToString().Replace("\r\n", "\n") + "\n";
    }

    private static JObject Refer(ManifestShape shape, IDictionary<string, JObject> definitions)
    {
        Define(shape, definitions);
        return new JObject { ["$ref"] = $"#/definitions/{shape.Name}" };
    }

    private static void Define(ManifestShape shape, IDictionary<string, JObject> definitions)
    {
        if (definitions.ContainsKey(shape.Name))
            return;

        // It is there before its parts are made, as a column has sections and a section has columns.
        var definition = definitions[shape.Name] = [];
        definition["description"] = shape.Description;

        if (shape.Each == null)
        {
            definition["type"] = "object";
            definition["properties"] = new JObject(shape.Keys.Select(key => new JProperty(key.Key, Describe(key.Value, definitions))));
            return;
        }

        var map = new JObject { ["type"] = "object", ["additionalProperties"] = Describe(shape.Each, definitions) };
        if (shape.Single == null)
            definition.Merge(map);
        else
            definition["anyOf"] = new JArray(Refer(shape.Single, definitions), map);
    }

    private static JObject Describe(ManifestKey key, IDictionary<string, JObject> definitions)
    {
        var schema = new JObject { ["description"] = key.Description };
        if (key.Values.HasFlag(KeyValue.Any) && key.Shape == null)
            return schema;

        var choices = new List<JToken>();
        if (key.Shape != null)
            choices.Add(Refer(key.Shape, definitions));
        if (key.Words is { Length: > 0 })
            choices.Add(new JObject { ["enum"] = new JArray(key.Words) });
        if (key.Values.HasFlag(KeyValue.Texts))
            choices.Add(new JObject { ["type"] = "array", ["items"] = new JObject { ["type"] = "string" } });
        if (key.Values.HasFlag(KeyValue.Number))
            choices.Add(new JObject { ["type"] = "number" });
        if (key.Values.HasFlag(KeyValue.Flag))
            choices.Add(new JObject { ["type"] = "boolean" });
        // Everything can be a text such as [variables('name')], which the generation works out.
        choices.Add(key.Values.HasFlag(KeyValue.Text)
            ? new JObject { ["type"] = "string" }
            : new JObject { ["type"] = "string", ["pattern"] = @"^\[" });

        if (choices is [JObject only])
            schema.Merge(only);
        else
            schema["anyOf"] = new JArray(choices);
        return schema;
    }
}
