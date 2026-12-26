using System.CommandLine;
using System.CommandLine.Parsing;

namespace EAVFW.Cli.Commands;

/// <summary>
/// A command of <c>eavfw</c>. Every class that is built on this one, and can be made without arguments, is a command; there is no other list.
/// </summary>
public abstract class EavfwCommand(string name, string description) : Command(name, description)
{
    /// <returns>One of <see cref="Output.ExitCodes"/>.</returns>
    public abstract Task<int> RunAsync(ParseResult arguments, CommandStreams streams, CancellationToken cancellation);
}

/// <param name="In">What the caller writes.</param>
/// <param name="Out">For the answer and nothing else.</param>
/// <param name="Error">For everything that is not the answer.</param>
public sealed record CommandStreams(Stream In, Stream Out, TextWriter Error);
