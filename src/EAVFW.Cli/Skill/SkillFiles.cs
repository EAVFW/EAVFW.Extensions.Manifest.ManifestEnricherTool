namespace EAVFW.Cli.Skill;

/// <summary>The files of the skill <c>eavfw</c> that are packed in this program.</summary>
internal static class SkillFiles
{
    private const string Prefix = "skill/";

    /// <returns>The files by their path in the folder of the skill, such as <c>references/manifest.md</c>.</returns>
    public static IReadOnlyDictionary<string, byte[]> Read()
    {
        var assembly = typeof(SkillFiles).Assembly;
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using var resource = assembly.GetManifestResourceStream(name)!;
            using var content = new MemoryStream();
            resource.CopyTo(content);
            files.Add(name[Prefix.Length..], WithUnixLines(content.ToArray()));
        }

        return files;
    }

    /// <summary>Git gives text other line ends on Windows, both where this program is built and in an app. That is no difference.</summary>
    public static bool AreSame(byte[] one, byte[] other) => WithUnixLines(one).AsSpan().SequenceEqual(WithUnixLines(other));

    private static byte[] WithUnixLines(byte[] content) =>
        content.Contains((byte)0) || !content.Contains((byte)'\r')
            ? content
            : [.. content.Where((value, at) => value != '\r' || at + 1 == content.Length || content[at + 1] != '\n')];
}
