using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <param name="Where">A path such as <c>entities/Order/*</c>, or null for everywhere.</param>
public sealed record RuleTurnedOff(string Rule, string Reason, string Where)
{
    public bool Covers(LintFinding finding) => finding.Code == Rule && (Where == null || Regex.IsMatch(
        finding.Path.Length > 0 ? finding.Path : finding.Position.File.Replace('\\', '/'),
        "^" + Regex.Escape(Where).Replace("\\*", ".*") + "$"));
}

/// <summary>
/// The one file that says what the linter leaves alone, and why: <c>eavfw-lint.json</c> beside the manifest.
/// </summary>
/// <remarks>Its name does not begin with <c>manifest.</c>, as the generation takes such files as parts of the manifest.</remarks>
public sealed class LintSettings
{
    public const string FileName = "eavfw-lint.json";

    /// <summary>What an app or a kit gives names to in code.</summary>
    public static readonly string[] NameKinds =
        ["controls", "cells", "panels", "views", "checks", "scripts", "icons", "commands", "functions"];

    private readonly List<LintFinding> _findings = [];
    private readonly Dictionary<string, string[]> _names = [];

    public static LintSettings None { get; } = new();

    public IReadOnlyList<RuleTurnedOff> Off { get; private set; } = [];

    /// <summary>Keys of the manifest that an extension or the app reads itself.</summary>
    public IReadOnlyCollection<string> ExtraKeys { get; private set; } = [];

    /// <summary>What is wrong in the file itself.</summary>
    public IReadOnlyList<LintFinding> Findings => _findings;

    /// <returns>Null when the settings do not say, so nobody knows whether a name is missing.</returns>
    public string[] GetNames(string kind) => _names.GetValueOrDefault(kind);

    public static LintSettings Read(string folder, IReadOnlyCollection<string> rules)
    {
        var file = Path.Combine(folder, FileName);
        return File.Exists(file) ? Parse(file, File.ReadAllText(file), rules) : None;
    }

    public static LintSettings Parse(string file, string text, IReadOnlyCollection<string> rules)
    {
        var settings = new LintSettings();
        var (root, findings) = ManifestReader.Parse(file, text);
        settings._findings.AddRange(findings);
        if (root == null)
            return settings;

        foreach (var member in root.Members.Where(member => member.Name is not ("off" or "extraKeys" or "names" or "$schema")))
            settings.Report(member.Position, $"the key '{member.Name}' is not known", "Use 'off', 'extraKeys' and 'names'.");

        settings.Off = [.. Items(root["off"]).Select(item => settings.ReadOff(item, rules)).Where(off => off != null)];
        settings.ExtraKeys = ReadTexts(root["extraKeys"]);
        foreach (var kind in root["names"]?.Members ?? [])
        {
            if (NameKinds.Contains(kind.Name))
                settings._names[kind.Name] = ReadTexts(kind.Value);
            else
                settings.Report(kind.Position, $"there are no names of the kind '{kind.Name}'", $"Use one of: {string.Join(", ", NameKinds)}.");
        }

        return settings;
    }

    private RuleTurnedOff ReadOff(ManifestNode item, IReadOnlyCollection<string> rules)
    {
        var rule = item["rule"]?.Text;
        var reason = item["reason"]?.Text;

        if (rule == null || !rules.Contains(rule))
        {
            var similar = rule == null ? null : Similar.Find(rules, rule);
            Report(item.Position, rule == null ? "an entry in 'off' has no 'rule'" : $"there is no rule '{rule}' that can be turned off",
                similar == null ? $"Write the code of a rule. '{CommandTexts.Current.Lint} --explain all' lists them." : $"Write '{similar}'.");
            return null;
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            Report(item.Position, $"the rule '{rule}' is turned off without a reason, so it stays on",
                $$"""Write { "rule": "{{rule}}", "reason": "why it does not hold here" }.""");
            return null;
        }

        return new RuleTurnedOff(rule, reason, item["where"]?.Text);
    }

    private void Report(SourcePosition position, string message, string fix) =>
        _findings.Add(new LintFinding(SettingsRule.RuleCode, LintSeverity.Error, position, "", message + ".", fix));

    private static IEnumerable<ManifestNode> Items(ManifestNode node) => node?.Items ?? [];

    private static string[] ReadTexts(ManifestNode node) => [.. Items(node).Select(item => item.Text).Where(text => text != null)];
}
