using System.CommandLine;
using System.Text;
using System.Text.RegularExpressions;
using EAVFW.Cli.Skill;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Skill;

/// <summary>What the skill says about this tool is true.</summary>
[TestClass]
public partial class SkillContentTests
{
    private static readonly Dictionary<string, string> Files = SkillFiles.Read().ToDictionary(file => file.Key, file => Encoding.UTF8.GetString(file.Value));

    [TestMethod]
    public void Every_command_it_names_exists()
    {
        var commands = Program.FindCommands().ToDictionary(command => command.Name);
        var named = Files.SelectMany(file => Commands().Matches(file.Value).Select(match => (file.Key, Match: match))).ToArray();
        Assert.IsTrue(named.Length > 0);

        foreach (var (file, match) in named)
        {
            Assert.IsTrue(commands.TryGetValue(match.Groups["name"].Value, out var command), $"{file}: {match.Value}");
            foreach (Match option in Options().Matches(match.Groups["rest"].Value))
                Assert.IsTrue(command.Options.Any(known => known.HasAlias(option.Value)), $"{file}: {match.Value}");
        }
    }

    [TestMethod]
    public void Every_document_it_links_to_is_there()
    {
        foreach (var (file, text) in Files)
        {
            foreach (Match link in Links().Matches(text))
            {
                var target = new Uri(new Uri("skill:///" + file), link.Groups["target"].Value).AbsolutePath.TrimStart('/');
                Assert.IsTrue(Files.ContainsKey(target) || target.EndsWith('/') && Files.Keys.Any(name => name.StartsWith(target, StringComparison.Ordinal)), $"{file}: {link.Value}");
            }
        }
    }

    [GeneratedRegex(@"dotnet eavfw (?!comes\b)(?<name>[a-z][a-z-]*)(?<rest>[^`\n]*)")]
    private static partial Regex Commands();

    [GeneratedRegex(@"(?<=\s)--[a-z-]+")]
    private static partial Regex Options();

    [GeneratedRegex(@"\]\((?<target>[^)#:\s]+)(#[^)]*)?\)")]
    private static partial Regex Links();
}
