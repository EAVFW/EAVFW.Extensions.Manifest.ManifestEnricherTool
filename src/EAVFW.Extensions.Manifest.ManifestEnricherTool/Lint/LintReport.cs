using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public enum LintFormat
{
    /// <summary>For people and coding agents.</summary>
    Text,
    /// <summary>For other programs.</summary>
    Json,
    /// <summary>GitHub shows the findings at the lines of a pull request.</summary>
    GitHub,
}

/// <summary>Writes what was found.</summary>
public static class LintReport
{
    public static string Write(LintResult result, LintFormat format, string folder) => format switch
    {
        LintFormat.Json => WriteJson(result, folder),
        LintFormat.GitHub => WriteGitHub(result, folder),
        _ => WriteText(result, folder),
    };

    /// <summary>One line in the form a build understands, so that it is shown at its place in an editor.</summary>
    public static string WriteForBuild(LintFinding finding, LintSeverity severity) =>
        $"{finding.Position.File}({Line(finding)},{Column(finding)}): {Name(severity)} {finding.Code}: {finding.Text} Fix: {finding.Fix}";

    private static string WriteText(LintResult result, string folder)
    {
        var text = new StringBuilder();
        foreach (var finding in result.Findings)
        {
            text.AppendLine($"{Relative(folder, finding)}:{Line(finding)}:{Column(finding)} {Name(finding.Severity)} {finding.Code} {finding.Text}");
            text.AppendLine($"  Fix: {finding.Fix}");
        }

        if (result.Findings.Count > 0)
            text.AppendLine();
        text.AppendLine(Summarize(result));
        if (result.Findings.Count > 0)
            text.AppendLine($"Run '{CommandTexts.Current.Lint} --explain {result.Findings[0].Code}' to read more about a rule, with an example.");
        return text.ToString();
    }

    private static string WriteJson(LintResult result, string folder) => JsonConvert.SerializeObject(new
    {
        errors = result.Errors,
        warnings = result.Warnings,
        turnedOff = result.TurnedOff,
        findings = result.Findings.Select(finding => new
        {
            code = finding.Code,
            severity = Name(finding.Severity),
            file = Relative(folder, finding),
            line = Line(finding),
            column = Column(finding),
            path = finding.Path,
            message = finding.Message,
            fix = finding.Fix,
        }),
    }, Formatting.Indented) + Environment.NewLine;

    private static string WriteGitHub(LintResult result, string folder)
    {
        var text = new StringBuilder();
        foreach (var finding in result.Findings)
        {
            text.AppendLine(
                $"::{Name(finding.Severity)} file={EscapeSetting(Relative(folder, finding))},line={Line(finding)},col={Column(finding)},title={EscapeSetting(finding.Code)}" +
                $"::{Escape($"{finding.Text}\nFix: {finding.Fix}")}");
        }

        return text.AppendLine(Summarize(result)).ToString();
    }

    private static string Summarize(LintResult result) =>
        (result.Findings.Count == 0 ? "Nothing is wrong." : $"{Count(result.Errors, "error")}, {Count(result.Warnings, "warning")}.") +
        (result.TurnedOff == 0 ? "" : $" {result.TurnedOff} more turned off in {LintSettings.FileName}.");

    private static string Count(int number, string name) => $"{number} {name}{(number == 1 ? "" : "s")}";

    private static string Name(LintSeverity severity) => severity == LintSeverity.Error ? "error" : "warning";

    private static int Line(LintFinding finding) => Math.Max(finding.Position.Line, 1);

    private static int Column(LintFinding finding) => Math.Max(finding.Position.Column, 1);

    private static string Relative(string folder, LintFinding finding) =>
        Path.GetRelativePath(folder, finding.Position.File).Replace('\\', '/');

    private static string Escape(string text) => text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");

    private static string EscapeSetting(string text) => Escape(text).Replace(":", "%3A").Replace(",", "%2C");
}
