using System.Text;
using EAVFW.Cli.Commands;

namespace EAVFW.Cli.Tests;

/// <summary>Runs <c>eavfw</c> in this process, as in a terminal.</summary>
public static class Cli
{
    public static async Task<(int Code, string Out, string Error)> RunAsync(params string[] args)
    {
        using var written = new MemoryStream();
        var error = new StringWriter();
        var code = await Program.RunAsync(args, new CommandStreams(Stream.Null, written, error));
        return (code, Encoding.UTF8.GetString(written.ToArray()), error.ToString());
    }
}
