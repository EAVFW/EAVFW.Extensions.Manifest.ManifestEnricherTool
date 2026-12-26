using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text;
using System.Text.Json.Serialization;
using EAVFW.Cli.Output;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli.Commands;

/// <summary>The answer of <c>eavfw show</c>.</summary>
public sealed record ShowReport : CommandReport
{
    /// <summary>All entities, or the one that was named with everything about it.</summary>
    [JsonPropertyOrder(1)]
    public IReadOnlyList<ShownEntity> Entities { get; init; } = [];

    [JsonPropertyOrder(1)]
    public ShownVersions? Versions { get; init; }
}

/// <param name="Model">The version of manifest.json.</param>
/// <param name="NewestKept">The newest in manifests/. Not there when none is kept.</param>
/// <param name="LocalDatabase">What the local database was given, or "not known".</param>
public sealed record ShownVersions(string? Model, string? NewestKept, string LocalDatabase);

/// <param name="Key">The name in the manifest.</param>
/// <param name="Table">The table, and the name in the address of the API.</param>
/// <param name="BuiltOn">The entity it takes attributes from.</param>
public sealed record ShownEntity(string Key, string? DisplayName, string? Table, string? BuiltOn = null,
    IReadOnlyList<ShownAttribute>? Attributes = null, IReadOnlyList<ShownPlace>? Views = null, IReadOnlyList<ShownPlace>? Forms = null);

/// <param name="Column">Not there for an attribute without a column, such as several choices.</param>
/// <param name="ApiName">The name in the JSON of the API, and in filters.</param>
/// <param name="Target">What a lookup points at.</param>
/// <param name="Options">The options of a choice with their numbers. The database and the API have the number.</param>
/// <param name="From">The entity it comes from, when the entity is built on another.</param>
public sealed record ShownAttribute(string Key, string? Column, string? ApiName, string Type, int? MaxLength, IReadOnlyList<string>? Target, IReadOnlyDictionary<string, int>? Options, bool Required, string? From);

/// <param name="Columns">The attributes that are shown, by key.</param>
public sealed record ShownPlace(string Name, IReadOnlyList<string> Columns);

public sealed class ShowCommand : ReportingCommand
{
    private readonly Argument<string?> _entity = new("entity", () => null, "The key of an entity, to see its attributes, views and forms. All entities without it");

    private readonly Option<string?> _model = AppModel.CreateOption();

    public ShowCommand() : base("show", "Show the entities and the versions, or the finished names, types, views and forms of one entity. It changes nothing")
    {
        Add(_entity);
        Add(_model);
    }

    protected override async Task<CommandReport> RunAsync(ParseResult arguments, CancellationToken cancellation)
    {
        var model = AppModel.Find(arguments.GetValueForOption(_model));
        using var check = await ModelCheck.RunAsync(model, "HEAD", cancellation, LintSubject.Manifest);
        if (check.Complete is not { } complete)
        {
            return new ShowReport
            {
                Command = Name,
                Summary = $"Cannot show it: {ReportText.Count(check.Errors, "error")} in the manifest.",
                Findings = [.. check.Findings.Where(finding => finding.Severity == "error")],
                Next = [$"Correct it, and run \"{CommandNames.Show}\" again."],
                ExitCode = ExitCodes.Correct,
            };
        }

        var versions = new ShownVersions(complete.Manifest.Version, ModelCheck.ReadKept(model).FirstOrDefault()?.Version,
            CompleteManifest.Read(model.Applied)?.Version ?? "not known");

        return arguments.GetValueForArgument(_entity) is { Length: > 0 } wanted
            ? ShowOne(Find(complete.Manifest, wanted), versions)
            : ShowAll(complete.Manifest, versions);
    }

    private ShowReport ShowAll(LintManifest manifest, ShownVersions versions)
    {
        var entities = manifest.Entities.Select(entity => new ShownEntity(entity.Key, DisplayName(entity), entity.TableName, entity.BaseMember?.Value.Text)).ToArray();
        return new ShowReport
        {
            Command = Name,
            Summary = $"{ReportText.Count(entities.Length, "entity", "entities")}, version {versions.Model}.",
            Entities = entities,
            Versions = versions,
            Details = ReportText.Table(["Entity", "Table", "Built on"], entities.Select(entity => new[] { entity.Key, entity.Table, entity.BuiltOn })) +
                $"\nVersion of the model:  {versions.Model}\nNewest in manifests/:  {versions.NewestKept ?? "none"}\nIn the local database: {versions.LocalDatabase}\n",
            Next = entities.Length > 0 ? [$"See one with its attributes: {CommandNames.Show} \"{entities[0].Key}\""] : [],
        };
    }

    private ShowReport ShowOne(LintEntity entity, ShownVersions versions)
    {
        var attributes = entity.AllAttributes.Select(attribute => new ShownAttribute(
            attribute.Key,
            attribute.HasColumn ? attribute.SchemaName : null,
            attribute.LogicalName,
            attribute.TypeNameNode?.Text ?? "string",
            int.TryParse(attribute.Type?["maxLength"]?.Written, out var length) ? length : null,
            attribute.Targets.Select(target => target.Text).OfType<string>().ToArray() is { Length: > 0 } targets ? targets : null,
            GetOptions(attribute),
            attribute.IsRequired,
            attribute.Entity == entity ? null : attribute.Entity.Key)).ToArray();
        var shown = new ShownEntity(entity.Key, DisplayName(entity), entity.TableName, entity.BaseMember?.Value.Text, attributes, Places(entity, "views"), Places(entity, "forms"));

        var text = new StringBuilder(ReportText.Table(["Attribute", "Column", "Name in the API", "Type", ""], attributes.Select(attribute => new[]
        {
            attribute.Key,
            attribute.Column ?? "(none)",
            attribute.ApiName,
            attribute.Type + (attribute.MaxLength == null ? "" : $" of {attribute.MaxLength}") + (attribute.Target == null ? "" : $" to {string.Join(", ", attribute.Target)}") +
                (attribute.Options == null ? "" : $": {string.Join(", ", attribute.Options.Select(option => $"{option.Value} {option.Key}"))}"),
            string.Join(", ", new[] { attribute.Required ? "required" : null, attribute.From == null ? null : $"from {attribute.From}" }.OfType<string>()),
        })));
        foreach (var (title, places) in new[] { ("Views", shown.Views!), ("Forms", shown.Forms!) })
        {
            text.Append(places.Count == 0 ? $"\n{title}: none\n" : $"\n{title}:\n");
            foreach (var place in places)
                text.Append($"  {place.Name}: {string.Join(", ", place.Columns)}\n");
        }

        return new ShowReport
        {
            Command = Name,
            Summary = $"{entity.Key}, in the table {entity.TableName}{(shown.BuiltOn == null ? "" : $", built on {shown.BuiltOn}")}. The API is at /api/entities/{entity.TableName}.",
            Entities = [shown],
            Versions = versions,
            Details = text.ToString(),
        };
    }

    private static LintEntity Find(LintManifest manifest, string wanted)
    {
        var plain = Similar.Simplify(wanted);
        return manifest.FindEntity(wanted)
            ?? manifest.Entities.FirstOrDefault(entity => new[] { entity.Key, entity.TableName, entity.LogicalName }.OfType<string>().Any(name => Similar.Simplify(name) == plain))
            ?? throw new CalledWrongException(
                $"There is no entity '{wanted}'.{(Similar.Find(manifest.Entities.Select(entity => entity.Key), wanted) is { } similar ? $" Did you mean '{similar}'?" : "")}",
                $"See them all: {CommandNames.Show}");
    }

    private static string? DisplayName(LintEntity entity) => entity.Node["displayName"]?.Text;

    private static Dictionary<string, int>? GetOptions(LintAttribute attribute)
    {
        var options = new Dictionary<string, int>();
        foreach (var option in attribute.Type?["options"]?.Named ?? [])
        {
            if (int.TryParse((option.Value.IsObject ? option.Value["value"] : option.Value)?.Written, out var number))
                options[option.Name] = number;
        }

        return options.Count == 0 ? null : options;
    }

    private static ShownPlace[] Places(LintEntity entity, string kind) =>
        [.. entity.Node[kind].Objects().Select(place => new ShownPlace(place.Name, [.. place.Value["columns"]?.Named.Select(column => column.Name) ?? []]))];
}
