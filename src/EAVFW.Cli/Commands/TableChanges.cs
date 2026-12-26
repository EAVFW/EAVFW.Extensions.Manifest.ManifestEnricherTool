using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli.Commands;

/// <summary>What is different in the tables between two complete manifests, in the words of what the framework does with it.</summary>
/// <remarks>The framework never renames or removes a table or a column. An attribute that exists is known by its key.</remarks>
public static class TableChanges
{
    public const string AddTable = "add-table";
    public const string AddColumn = "add-column";
    public const string UnusedTable = "unused-table";
    public const string UnusedColumn = "unused-column";
    public const string ChangeType = "change-type";
    public const string ChangeKeys = "change-keys";
    public const string RequiredLater = "required-later";
    public const string NowRequired = "now-required";
    public const string NoEffect = "no-effect";

    /// <summary>False for what is told only so that nobody waits for it.</summary>
    public static bool ChangesDatabase(ReportChange change) => change.Kind is not (UnusedTable or UnusedColumn or NoEffect);

    /// <param name="before">What the tables were made from, or null when there are none.</param>
    /// <param name="beforeThat">The version before that one, or null. A demand for a value comes one version after its column.</param>
    public static IReadOnlyList<ReportChange> Compare(LintManifest? before, LintManifest after, LintManifest? beforeThat = null)
    {
        if (before == null)
            return [.. after.Entities.Where(HasTable).Select(NewTable)];

        var changes = new ModelChanges(before, after);
        var byEntity = changes.Entities.ToDictionary(change => change.After);
        return
        [
            .. changes.Added.Where(HasTable).Select(NewTable),
            .. from table in changes.Entities
               where HasTable(table.After)
               from change in DescribeTable(table).Concat(GetEntitiesOfTable(table.After)
                   .SelectMany(entity => byEntity.TryGetValue(entity, out var of) ? DescribeColumns(of, table.After, beforeThat?.FindEntity(of.After.Key)) : []))
               select change,
            .. changes.Removed.Where(HasTable).Select(entity => new ReportChange(UnusedTable, entity.Path, entity.TableName, null, "no longer in the model. The table stays, with its data")),
        ];
    }

    /// <summary>The type as one says it: "text of 40", "lookup to Company".</summary>
    public static string DescribeType(LintAttribute attribute)
    {
        var name = attribute.TypeName ?? "string";
        var length = attribute.Type?["maxLength"]?.Written;
        return name switch
        {
            "string" or "text" => length == null ? "text" : $"text of {length}",
            "lookup" when attribute.Target != null => $"lookup to {attribute.Target}",
            _ => attribute.TypeNameNode?.Text ?? name,
        };
    }

    private static ReportChange NewTable(LintEntity entity) => new(AddTable, entity.Path, entity.TableName, null, "new table");

    private static IEnumerable<ReportChange> DescribeTable(EntityChange change)
    {
        var table = change.Before.TableName;
        if (table != change.After.TableName)
        {
            yield return new ReportChange(NoEffect, change.After.Path, table, null,
                $"the model now says {change.After.TableName}, but no table is made or renamed. Write \"collectionSchemaName\": \"{table}\"");
        }

        var before = change.Before.Node["keys"].Keys();
        var after = change.After.Node["keys"].Keys();
        foreach (var (name, key) in after.Where(key => !before.TryGetValue(key.Key, out var earlier) || !ManifestExpander.IsSame(earlier, key.Value)))
        {
            var columns = (key.Items.Count > 0 ? key.Items : key["columns"]?.Items ?? []).Select(column => column.Text);
            yield return new ReportChange(ChangeKeys, $"{change.After.Path}/keys/{name}", change.After.TableName, null, key["unique"] is { IsFalse: true }
                ? $"new index on {string.Join(", ", columns)}"
                : $"new unique key on {string.Join(", ", columns)}. The change stops if two records have the same value");
        }

        foreach (var name in before.Keys.Except(after.Keys))
            yield return new ReportChange(ChangeKeys, $"{change.After.Path}/keys/{name}", change.After.TableName, null, "the key is removed");
    }

    /// <param name="change">The entity, or one that it is built on when their columns are in one table.</param>
    /// <param name="beforeThat">The same entity one version earlier, or null when it was not there.</param>
    private static IEnumerable<ReportChange> DescribeColumns(EntityChange change, LintEntity table, LintEntity? beforeThat)
    {
        ReportChange Describe(string kind, LintAttribute attribute, string note, string? column = null) =>
            new(kind, attribute.Path, table.TableName, column ?? attribute.SchemaName, note);

        var renamed = change.Renamed.ToDictionary(pair => pair.After, pair => pair.Before);
        foreach (var attribute in change.After.Attributes.Where(attribute => renamed.ContainsKey(attribute) || change.Added.Contains(attribute)))
        {
            if (renamed.TryGetValue(attribute, out var earlier) && earlier.SchemaName == attribute.SchemaName)
            {
                yield return Describe(AddColumn, attribute,
                    $"the key is new, so the framework makes a new column, but {earlier.SchemaName} is there already and the change stops. Keep the key '{earlier.Key}'");
                continue;
            }

            var note = $"new column, {DescribeType(attribute)}" +
                (earlier == null ? "" : $". It looks like {earlier.Key} with a new name. The old values stay in {earlier.SchemaName}");
            yield return attribute.IsRequired
                ? Describe(RequiredLater, attribute, $"{note}. This version makes the column. The next version makes it required, and stops if a record has no value")
                : Describe(AddColumn, attribute, note);
        }

        foreach (var (before, after) in change.Same.Where(pair => pair.Before.HasColumn && pair.After.HasColumn))
        {
            if (before.SchemaName != after.SchemaName)
            {
                yield return Describe(NoEffect, after,
                    $"the model now says {after.SchemaName}, but the column keeps its name. Write \"schemaName\": \"{before.SchemaName}\", \"logicalName\": \"{before.LogicalName}\"", before.SchemaName);
            }

            var (from, to) = (DescribeType(before), DescribeType(after));
            if (before.TypeName != after.TypeName || Setting(before, "maxLength") != Setting(after, "maxLength"))
                yield return Describe(ChangeType, after, $"{from} becomes {to}. Values that are there may not fit");
            else if (before.Target != after.Target)
                yield return Describe(NoEffect, after, $"{from} becomes {to} in the model, but the column goes on pointing at {before.Target}");
            else if (SqlSettings(before) != SqlSettings(after))
                yield return Describe(NoEffect, after, "the precision of a column that exists is not changed");

            if (before.IsRequired != after.IsRequired)
            {
                yield return Describe(NoEffect, after, after.IsRequired
                    ? "'required' on a column that exists does nothing in the database"
                    : "a column that demands a value goes on doing it, also without 'required'");
            }
            else if (after.IsRequired && beforeThat != null && beforeThat.Attributes.All(attribute => attribute.Key != after.Key))
            {
                yield return Describe(NowRequired, after, "the version before this one made the column. This version makes it required, and stops if a record has no value");
            }
        }

        foreach (var attribute in change.Removed.Where(attribute => !renamed.ContainsValue(attribute)))
            yield return Describe(UnusedColumn, attribute, "no longer in the model. The column stays, with its data");
    }

    private static string? Setting(LintAttribute attribute, string name) => attribute.Type?[name]?.Written;

    private static string SqlSettings(LintAttribute attribute) =>
        string.Join(" ", attribute.Type?["sql"]?.Named.Select(member => $"{member.Name}={member.Value.Written}") ?? []);

    /// <summary>An entity that others are built on with a table each (TPC), and that has no records itself, has no table.</summary>
    private static bool HasTable(LintEntity entity) =>
        entity.TableName != null && !(entity.Node["abstract"] is { IsTrue: true } && IsTablePerType(entity));

    /// <summary>The entity, and those it is built on when their columns are in its table.</summary>
    private static IEnumerable<LintEntity> GetEntitiesOfTable(LintEntity entity)
    {
        var seen = new HashSet<LintEntity>();
        for (var at = entity; at != null && seen.Add(at); at = IsTablePerType(at) ? at.Base : null)
            yield return at;
    }

    private static bool IsTablePerType(LintEntity entity) =>
        (entity.Base?.Node["mappingStrategy"]?.Text ?? entity.Node["mappingStrategy"]?.Text ?? entity.BaseMember?.Name)?.Equals("TPC", StringComparison.OrdinalIgnoreCase) == true;

    private static Dictionary<string, ManifestNode> Keys(this ManifestNode? keys) =>
        keys?.Named.ToDictionary(key => key.Name, key => key.Value) ?? [];
}
