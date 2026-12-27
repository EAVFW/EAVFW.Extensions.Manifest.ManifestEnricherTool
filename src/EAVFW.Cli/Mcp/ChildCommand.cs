using System.Diagnostics;
using System.Text;
using System.Text.Json;
using EAVFW.Cli.Output;

namespace EAVFW.Cli.Mcp;

/// <summary>Runs a command of this same program in a process of its own, so that nothing it writes gets into the protocol.</summary>
/// <param name="log">Gets what the command writes to stderr.</param>
internal sealed class ChildCommand(TextWriter log)
{
    private const int LinesKept = 40;

    /// <returns>The object the command wrote, or one with the same shape when it wrote none, and its exit code.</returns>
    public async Task<(JsonElement Report, int ExitCode)> RunAsync(string[] arguments, CancellationToken cancellation)
    {
        var start = StartInfo(arguments);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"'{start.FileName}' did not start.");

        // The input of this process is the protocol. The command gets an empty one.
        process.StandardInput.Close();

        var lines = new Queue<string>();
        var answer = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = ReadErrorsAsync(process.StandardError, lines, cancellation);
        try
        {
            await process.WaitForExitAsync(cancellation);
            await errors;
            var text = await answer;
            return Read(arguments[0], text, process.ExitCode, string.Join('\n', lines));
        }
        catch (OperationCanceledException)
        {
            Stop(process);
            throw;
        }
    }

    internal static (JsonElement Report, int ExitCode) Read(string command, string answer, int exitCode, string errors)
    {
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                return (document.RootElement.Clone(), exitCode);
        }
        catch (JsonException)
        {
        }

        var said = string.Join('\n', new[] { answer.Trim(), errors.Trim() }.Where(text => text.Length > 0));
        var report = new CommandReport
        {
            Command = command,
            Summary = $"eavfw itself failed: '{command}' gave no answer. It said: {(said.Length > 0 ? said : "nothing")}",
            Next = ["Stop, and tell the user."],
            ExitCode = ExitCodes.Failed,
        };
        using var made = JsonDocument.Parse(report.ToJson());
        return (made.RootElement.Clone(), report.ExitCode);
    }

    private static ProcessStartInfo StartInfo(string[] arguments)
    {
        var start = new ProcessStartInfo
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        // An app runs the tool as "dotnet eavfw", and then this process is dotnet. A tool for the whole machine has a program of its own.
        var program = typeof(ChildCommand).Assembly;
        var isOwnProgram = Path.GetFileNameWithoutExtension(Environment.ProcessPath) == program.GetName().Name;
        if (isOwnProgram)
        {
            start.FileName = Environment.ProcessPath!;
        }
        else
        {
            start.FileName = Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet"
                ? Environment.ProcessPath!
                : Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet";
            start.ArgumentList.Add("exec");
            start.ArgumentList.Add(program.Location);
        }

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        return start;
    }

    private async Task ReadErrorsAsync(StreamReader errors, Queue<string> lines, CancellationToken cancellation)
    {
        while (await errors.ReadLineAsync(cancellation) is { } line)
        {
            lock (log)
                log.WriteLine(line);
            lines.Enqueue(line);
            if (lines.Count > LinesKept)
                lines.Dequeue();
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It ended by itself.
        }
    }
}
