using System.Text;

namespace EAVFW.Cli.Output;

/// <summary>Writes a report for people.</summary>
public static class ReportText
{
    public static string Write(CommandReport report)
    {
        var text = new StringBuilder().Append(report.Summary).Append('\n');

        if (report.Findings.Count > 0)
            text.Append('\n');
        foreach (var finding in report.Findings)
        {
            var place = finding.File == null ? "" : finding.Line == null ? $"{finding.File}: " : $"{finding.File}:{finding.Line}:{finding.Column}: ";
            var path = string.IsNullOrEmpty(finding.Path) ? "" : $"{finding.Path}: ";
            text.Append($"{place}{finding.Severity}: {path}{finding.Message} [{finding.Code}]\n");
            if (!string.IsNullOrEmpty(finding.Fix))
                text.Append($"  {finding.Fix}\n");
        }

        if (report.Details.Length > 0)
            text.Append('\n').Append(report.Details.TrimEnd()).Append('\n');

        if (report.Next.Count > 0)
            text.Append('\n');
        foreach (var step in report.Next)
            text.Append($"Next: {step}\n");

        return text.ToString();
    }

    public static string Count(int number, string one, string? more = null) => $"{number} {(number == 1 ? one : more ?? one + "s")}";

    /// <summary>Columns with a heading, as wide as they need.</summary>
    public static string Table(string[] heading, IEnumerable<string?[]> rows)
    {
        var all = rows.Prepend(heading).ToArray();
        var widths = heading.Select((_, column) => all.Max(row => row[column]?.Length ?? 0)).ToArray();
        return string.Concat(all.Select(row => $"  {string.Join("  ", row.Select((cell, column) => (cell ?? "").PadRight(widths[column])))}".TrimEnd() + "\n"));
    }
}
