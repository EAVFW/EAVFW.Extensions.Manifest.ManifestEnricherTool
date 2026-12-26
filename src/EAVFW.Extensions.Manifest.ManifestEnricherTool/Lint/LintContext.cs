using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>An object of a known kind in the manifest, such as a view or a field on a form.</summary>
/// <param name="Name">Its key.</param>
/// <param name="Entity">The entity it belongs to, or null.</param>
/// <param name="Parent">What it stands in, or null for the manifest.</param>
public sealed record ManifestPlace(ManifestShape Shape, string Name, string Path, ManifestNode Node, LintEntity Entity, ManifestPlace Parent)
{
    /// <summary>Goes outwards until something of this kind comes.</summary>
    public ManifestPlace Find(ManifestShape shape)
    {
        var place = this;
        while (place != null && place.Shape != shape)
            place = place.Parent;
        return place;
    }
}

/// <summary>An earlier version, kept in <c>manifests</c>.</summary>
public sealed record KeptManifest(string File, LintManifest Manifest);

/// <summary>Everything a rule can look at.</summary>
public sealed class LintContext
{
    private readonly Lazy<IReadOnlyList<ManifestPlace>> _places;
    private readonly Lazy<ModelChanges> _changes;
    private readonly Lazy<ProjectFiles> _project;
    private readonly Lazy<bool> _makesCode;

    public LintContext(string folder, LintManifest manifest, IReadOnlyList<KeptManifest> kept, LintSettings settings)
    {
        Folder = folder;
        Manifest = manifest;
        Kept = kept;
        Settings = settings;
        _places = new Lazy<IReadOnlyList<ManifestPlace>>(() => [.. Walk(null, ManifestKeys.Manifest, "", "", Manifest.Root, null)]);
        _changes = new Lazy<ModelChanges>(() => Newest == null ? null : new ModelChanges(Newest.Manifest, Manifest));
        _project = new Lazy<ProjectFiles>(() => new ProjectFiles(Folder));
        _makesCode = new Lazy<bool>(() => Directory.Exists(Folder) && Directory.EnumerateFiles(Folder, "*.csproj")
            .Any(file => File.ReadAllText(file).Contains("SourceGenerator", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The folder of the manifest.</summary>
    public string Folder { get; }

    public LintManifest Manifest { get; }

    /// <summary>The earlier versions, the newest first.</summary>
    public IReadOnlyList<KeptManifest> Kept { get; }

    public KeptManifest Newest => Kept.FirstOrDefault();

    public LintSettings Settings { get; }

    /// <summary>What the reader found on its way.</summary>
    public IReadOnlyList<LintFinding> ReadFindings { get; init; } = [];

    /// <summary>The commit that kept versions are compared with.</summary>
    public string Since { get; init; } = "HEAD";

    /// <summary>What is different from the newest kept version. Null when there is none.</summary>
    public ModelChanges Changes => _changes.Value;

    public ProjectFiles Project => _project.Value;

    /// <summary>
    /// How bad a name is that C# does not take: the project beside the manifest makes code from it, or the names are used without code.
    /// </summary>
    public LintSeverity CodeSeverity => _makesCode.Value ? LintSeverity.Error : LintSeverity.Warning;

    public IReadOnlyList<ManifestPlace> Places => _places.Value;

    public IEnumerable<ManifestPlace> PlacesOf(ManifestShape shape) => Places.Where(place => place.Shape == shape);

    public IEnumerable<LintAttribute> Attributes => Manifest.Entities.SelectMany(entity => entity.Attributes);

    private IEnumerable<ManifestPlace> Walk(ManifestPlace parent, ManifestShape shape, string name, string path, ManifestNode node, LintEntity entity)
    {
        shape = shape.For(node);
        if (shape == ManifestKeys.Entity)
            entity = Manifest.FindEntity(name);

        var place = new ManifestPlace(shape, name, path, node, entity, parent);
        yield return place;

        foreach (var member in node.Named)
        {
            var next = shape.Each ?? shape.Keys.GetValueOrDefault(member.Name);
            if (next?.Shape == null || !member.Value.IsObject)
                continue;

            foreach (var inner in Walk(place, next.Shape, member.Name, path.Length == 0 ? member.Name : $"{path}/{member.Name}", member.Value, entity))
                yield return inner;
        }
    }
}
