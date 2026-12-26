namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>
/// How the reader calls the commands that the texts name. This is the only place for it: the linter is used by two programs, and each sends its reader to its own commands.
/// </summary>
public sealed record CommandTexts
{
    /// <summary>What the program that runs now is called. A program sets it before it does anything else.</summary>
    public static CommandTexts Current { get; set; } = new();

    public string Tool { get; init; } = "eavfw-manifest";

    public string Lint { get; init; } = "eavfw-manifest lint";

    /// <summary>Makes the complete manifest.</summary>
    public string Generate { get; init; } = "npm run gm";

    /// <summary>What to do when the tables change in a version that is in use.</summary>
    public string BeginVersion { get; init; } =
        "Put your change aside, run 'dotnet tool run eavfw-manifest manifest new-migration' with the folder of this manifest, and make the change after that.";
}
