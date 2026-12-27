using System.Text.Json;
using System.Text.Json.Serialization;

namespace EAVFW.Cli.Output;

/// <summary>What a command answers. With <c>--json</c> it is written as it is here.</summary>
/// <remarks>A property may come in any release. None is removed or gets another meaning inside a major version.</remarks>
public record CommandReport
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public bool Ok => ExitCode == ExitCodes.Done;

    public required string Command { get; init; }

    /// <summary>One sentence.</summary>
    public required string Summary { get; init; }

    public IReadOnlyList<ReportFinding> Findings { get; init; } = [];

    public IReadOnlyList<ReportChange> Changes { get; init; } = [];

    /// <summary>The files that were written, from the root of the app.</summary>
    public IReadOnlyList<string> Written { get; init; } = [];

    /// <summary>What to do now, one sentence for each step.</summary>
    public IReadOnlyList<string> Next { get; init; } = [];

    [JsonIgnore]
    public int ExitCode { get; init; }

    /// <summary>What stands between the summary and the next step when people read it. The findings are written without it.</summary>
    [JsonIgnore]
    public string Details { get; init; } = "";

    public string ToJson() => JsonSerializer.Serialize(this, GetType(), Json);
}

/// <param name="Severity"><c>error</c> or <c>warning</c>.</param>
/// <param name="File">From the root of the app, with <c>/</c>.</param>
/// <param name="Path">Where in the manifest, such as <c>entities/Company/views/All Companies</c>.</param>
public sealed record ReportFinding(string Code, string Severity, string? File, int? Line, int? Column, string? Path, string Message, string? Fix);

/// <summary>One thing that is different in the tables.</summary>
/// <param name="Path">Where in the manifest, such as <c>entities/Company/attributes/Phone</c>.</param>
public sealed record ReportChange(string Kind, string Path, string? Table, string? Column, string Note);
