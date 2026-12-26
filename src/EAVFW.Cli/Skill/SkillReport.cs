using System.Text.Json.Serialization;
using EAVFW.Cli.Output;

namespace EAVFW.Cli.Skill;

/// <summary>The answer of <c>eavfw skill</c>. The files that are new or replaced are in <see cref="CommandReport.Written"/>.</summary>
public sealed record SkillReport : CommandReport
{
    /// <summary>The files that were there with another text. They are in <see cref="CommandReport.Written"/> too.</summary>
    [JsonPropertyOrder(1)]
    public IReadOnlyList<string> Replaced { get; init; } = [];

    /// <summary>The files that are no longer part of the skill, and were removed.</summary>
    [JsonPropertyOrder(1)]
    public IReadOnlyList<string> Removed { get; init; } = [];
}
