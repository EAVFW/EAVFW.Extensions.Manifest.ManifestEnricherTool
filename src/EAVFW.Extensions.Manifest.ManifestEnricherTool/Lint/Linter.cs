using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Semver;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <param name="TurnedOff">What was found by rules that are turned off, so that nobody forgets them.</param>
public sealed record LintResult(IReadOnlyList<LintFinding> Findings, int TurnedOff)
{
    public int Errors => Findings.Count(finding => finding.Severity == LintSeverity.Error);

    public int Warnings => Findings.Count - Errors;
}

/// <summary>
/// Runs the rules on the manifest of a folder. It needs no database and changes nothing.
/// </summary>
public static class Linter
{
    public const string RuleBroke = "the rule could not finish, so nobody knows whether this mistake is there";

    /// <summary>All rules by code.</summary>
    public static IReadOnlyList<LintRule> Rules { get; } =
    [
        .. typeof(LintRule).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(LintRule)) && !type.IsAbstract)
            .Select(type => (LintRule)Activator.CreateInstance(type))
            .OrderBy(rule => rule.Code, StringComparer.Ordinal),
    ];

    /// <param name="folder">The folder with <c>manifest.json</c>.</param>
    /// <param name="subjects">What to look at. Everything when it is left out.</param>
    public static LintResult Run(string folder, string manifestFile = "manifest.json", string since = "HEAD", params LintSubject[] subjects)
    {
        var settings = LintSettings.Read(folder, [.. Rules.Where(rule => !rule.IsAlwaysOn).Select(rule => rule.Code)]);

        var files = ManifestMerger.GetManifestFiles(folder).Skip(1).Where(file => Path.GetFileName(file) != manifestFile).Order(StringComparer.Ordinal).Prepend(Path.Combine(folder, manifestFile)).ToArray();
        var parts = files.Select(file => ManifestReader.Read(file)).ToArray();
        var kept = GetKeptFiles(folder).Select(file => (file, read: ManifestReader.Read(file))).ToArray();
        IReadOnlyList<LintFinding> found = [.. parts.SelectMany(part => part.Findings), .. kept.SelectMany(version => version.read.Findings)];

        if (parts.Concat(kept.Select(version => version.read)).Any(part => part.Root == null))
            return Select([.. settings.Findings, .. found.Where(finding => finding.Code == BrokenJson.RuleCode)], settings);

        var written = parts[0].Root;
        foreach (var part in parts.Skip(1))
            ManifestExpander.AddPart(written, part.Root);

        // The manifest of an app is called manifest.json. Those with another name are put into one.
        var context = new LintContext(folder, new LintManifest(written, isPart: manifestFile != "manifest.json"), Sort(kept.Select(version => new KeptManifest(version.file, new LintManifest(version.read.Root)))), settings)
        {
            ReadFindings = [.. settings.Findings, .. found],
            Since = since,
        };

        return Run(context, subjects);
    }

    public static LintResult Run(LintContext context, params LintSubject[] subjects) =>
        Select(Rules.Where(rule => subjects.Length == 0 || subjects.Contains(rule.Subject)).SelectMany(rule => Check(rule, context)), context.Settings);

    /// <summary>A rule that breaks must not hide what the others find.</summary>
    private static IReadOnlyList<LintFinding> Check(LintRule rule, LintContext context)
    {
        try
        {
            return [.. rule.Check(context)];
        }
        catch (Exception exception)
        {
            return
            [
                new LintFinding(rule.Code, LintSeverity.Warning, new SourcePosition(Path.Combine(context.Folder, "manifest.json"), 0, 0), "",
                    $"{RuleBroke}: {exception.Message}", "This is a mistake in the linter. Please report it with the part of the manifest it is about."),
            ];
        }
    }

    private static LintResult Select(IEnumerable<LintFinding> findings, LintSettings settings)
    {
        // A part that is used in several places is written once, so it is told once.
        var all = findings
            .DistinctBy(finding => (finding.Code, finding.Position, finding.Position.Line == 0 ? finding.Message : ""))
            .OrderBy(finding => finding.Position.File, StringComparer.Ordinal)
            .ThenBy(finding => finding.Position.Line)
            .ThenBy(finding => finding.Position.Column)
            .ToArray();
        var shown = all.Where(finding => !settings.Off.Any(off => off.Covers(finding))).ToArray();

        return new LintResult(shown, all.Length - shown.Length);
    }

    private static string[] GetKeptFiles(string folder)
    {
        var kept = Path.Combine(folder, "manifests");
        return Directory.Exists(kept) ? [.. Directory.GetFiles(kept, "manifest.*.g.json").Order(StringComparer.Ordinal)] : [];
    }

    private static IReadOnlyList<KeptManifest> Sort(IEnumerable<KeptManifest> versions) =>
        [.. versions
            .Where(version => ReadVersion(version.Manifest) != null)
            .OrderByDescending(version => ReadVersion(version.Manifest), SemVersion.SortOrderComparer)];

    /// <returns>Null when it is not a version.</returns>
    public static SemVersion ReadVersion(LintManifest manifest) =>
        SemVersion.TryParse(manifest.Version ?? "", SemVersionStyles.Strict, out var version) ? version : null;
}
