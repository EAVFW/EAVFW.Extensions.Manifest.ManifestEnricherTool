using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LibGit2Sharp;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class KeptVersionEdited : LintRule
{
    public override string Code => "kept-version-edited";

    public override LintSubject Subject => LintSubject.Project;

    public override string Title => "A kept version that was changed";

    public override string Explanation =>
        "The files in manifests/ are the versions that databases already have. A database runs each version once, so a " +
        "change in one of them reaches new databases only, and two databases with the same version are no longer the " +
        "same. The files are compared with a commit: HEAD, or the one given with --since. In a pull request, use the " +
        "branch it goes to.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.0", "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Note": { "type": "string" }
        } } } }
        """,
        Right: """
        { "version": "1.0.0", "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }
        } } } }
        """,
        File: "src/Crm.Models/manifests/manifest.1.0.0.g.json");

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var root = Repository.Discover(context.Folder);
        return root == null ? [] : Compare(context, root);
    }

    private IEnumerable<LintFinding> Compare(LintContext context, string root)
    {
        using var repository = new Repository(root);
        var commit = repository.Lookup<Commit>(context.Since);
        var top = repository.Info.WorkingDirectory;
        if (commit == null || top == null)
            yield break;

        var folder = Path.GetRelativePath(top, Path.Combine(context.Folder, "manifests")).Replace('\\', '/');
        if (commit[folder]?.Target is not Tree kept)
            yield break;

        foreach (var entry in kept.Where(entry => entry.Target is Blob && Regex.IsMatch(entry.Name, @"^manifest\..+\.g\.json$")))
        {
            var file = Path.Combine(context.Folder, "manifests", entry.Name);
            var isThere = File.Exists(file);
            if (isThere && Read(File.ReadAllText(file)) == Read(((Blob)entry.Target).GetContentText()))
                continue;

            yield return Report(new SourcePosition(file, 0, 0), "",
                $"this version was already committed, so it must not {(isThere ? "change" : "go away")}. Databases that have it will not run it again.",
                $"Take the file back with 'git checkout {(context.Since == "HEAD" ? "HEAD" : commit.Sha[..8])} -- {folder}/{entry.Name}', and make your change in manifest.json with a new version.");
        }
    }

    private static string Read(string text) => text.TrimStart('\uFEFF').Replace("\r\n", "\n").TrimEnd();
}
