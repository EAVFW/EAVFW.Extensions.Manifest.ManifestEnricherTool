namespace EAVFW.Cli.Output;

public static class ExitCodes
{
    /// <summary>Done. There can be warnings.</summary>
    public const int Done = 0;

    /// <summary>Something must be corrected first.</summary>
    public const int Correct = 1;

    /// <summary>The command was called wrong, or no model was found.</summary>
    public const int CalledWrong = 2;

    /// <summary>The tool itself failed.</summary>
    public const int Failed = 3;
}
