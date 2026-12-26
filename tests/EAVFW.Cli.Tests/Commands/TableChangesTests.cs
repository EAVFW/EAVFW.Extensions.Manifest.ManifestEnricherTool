using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Commands;

/// <summary>What is less common than the edits in <see cref="GenerateTests"/>.</summary>
[TestClass]
public class TableChangesTests
{
    private const string Company = """
        "Company": { "pluralName": "Companies", "attributes": { "Name": { "isPrimaryField": true } } }
        """;

    [DataTestMethod]
    [DataRow("", """ , "Deal": { "pluralName": "Deals", "attributes": { "Name": { "isPrimaryField": true } } } """, "add-table Deals")]
    [DataRow(""" , "Deal": { "pluralName": "Deals", "attributes": { "Name": { "isPrimaryField": true } } } """, "", "unused-table Deals")]
    public Task An_entity(string before, string after, string expected) => AssertChanges(Company + before, Company + after, expected);

    [DataTestMethod]
    [DataRow("", """ "IX_A": ["Name"] """, "new unique key on Name. The change stops if two records have the same value")]
    [DataRow("", """ "IX_A": { "columns": ["Name"], "unique": false } """, "new index on Name")]
    [DataRow(""" "IX_A": ["Name"] """, "", "the key is removed")]
    [DataRow(""" "IX_A": ["Name"] """, """ "IX_A": { "columns": ["Name"], "unique": false } """, "new index on Name")]
    public async Task A_key(string before, string after, string note)
    {
        string With(string keys) => Company.Replace("\"attributes\"", $"\"keys\": {{ {keys} }}, \"attributes\"");
        StringAssert.Contains((await CompareAsync(With(before), With(after))).Single(), $"change-keys Companies | {note}");
    }

    [DataTestMethod]
    [DataRow(""" "Tel": { "type": "string", "schemaName": "Tel" } """, """ "Phone": { "type": "string", "schemaName": "Tel" } """, "add-column Companies.Tel | the key is new, so the framework makes a new column, but Tel is there already and the change stops. Keep the key 'Tel'")]
    [DataRow(""" "Tel": { "type": "string" } """, """ "Tel": { "type": "string", "locale": { "1030": { "displayName": "Telefon" } } } """, null)]
    [DataRow(""" "Tel": { "type": "string" } """, """ "Tel": { "type": "string", "schemaName": "Phone" } """, "no-effect Companies.Tel | the model now says Phone, but the column keeps its name")]
    [DataRow(""" "Size": { "type": "integer" } """, """ "Size": { "type": "decimal" } """, "change-type Companies.Size | integer becomes decimal")]
    [DataRow(""" "Tel": { "type": { "type": "string", "required": true } } """, """ "Tel": { "type": "string" } """, "no-effect Companies.Tel | a column that demands a value goes on doing it")]
    [DataRow(""" "Parent": { "type": { "type": "lookup", "referenceType": "Company" } } """, """ "Parent": { "type": { "type": "lookup", "referenceType": "Place" } } """, "no-effect Companies.ParentId | lookup to Company becomes lookup to Place in the model, but the column goes on pointing at Company")]
    [DataRow(""" "Tel": { "type": "string" } """, """ "Tel": { "type": "string", "displayName": "Telephone" } """, "no-effect Companies.Tel | the model now says Telephone, but the column keeps its name. Write \"schemaName\": \"Tel\"")]
    public async Task An_attribute(string before, string after, string? expected)
    {
        const string Place = """, "Place": { "pluralName": "Places", "attributes": { "Name": { "isPrimaryField": true } } }""";
        string With(string attribute) => Company.Replace("\"attributes\": {", $"\"attributes\": {{ {attribute},") + Place;
        await AssertChanges(With(before), With(after), expected);
    }

    /// <summary>With a table for each entity the columns of the base are in the table of the entity too.</summary>
    [DataTestMethod]
    [DataRow("TPT", "Bases.Phone")]
    [DataRow("TPC", "Companies.Phone")]
    public async Task An_attribute_of_the_entity_it_is_built_on(string strategy, string column)
    {
        string With(string attribute) => $$"""
            "Base": { "pluralName": "Bases", "abstract": true, "mappingStrategy": "{{strategy}}", "attributes": { "Id": { "isPrimaryKey": true, "type": "guid" }{{attribute}} } },
            {{Company.Replace("\"pluralName\"", $"\"{strategy}\": \"Base\", \"pluralName\"")}}
            """;
        var changes = await CompareAsync(With(""), With(""", "Phone": { "type": "string" }"""));
        Assert.AreEqual(column, string.Join(" ", changes.Select(change => change.Split(' ')[1])));
    }

    private static async Task AssertChanges(string before, string after, string? expected)
    {
        var changes = await CompareAsync(before, after);
        if (expected == null)
            Assert.AreEqual(0, changes.Length, string.Join('\n', changes));
        else
            StringAssert.StartsWith(changes.Single(), expected);
    }

    private static async Task<string[]> CompareAsync(string before, string after)
    {
        string Manifest(string version, string entities) => $$"""{ "version": "{{version}}", "entities": { {{entities}} } }""";
        using var app = new TestApp(Manifest("1.0.0", before));
        await app.StartAsync();
        app.ManifestText = Manifest("1.0.1", after);
        using var json = JsonDocument.Parse(await app.SucceedAsync("generate", "--json"));
        return [.. json.RootElement.GetProperty("changes").EnumerateArray().Select(change =>
            $"{change.GetProperty("kind").GetString()} {change.GetProperty("table").GetString()}{(change.TryGetProperty("column", out var column) ? "." + column.GetString() : "")} | {change.GetProperty("note").GetString()}")];
    }
}
