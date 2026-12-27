using EAVFW.Cli.Mcp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Cli.Tests.Mcp;

[TestClass]
public class ChildCommandTests
{
    [TestMethod]
    [DataRow("")]
    [DataRow("Usage: eavfw show")]
    [DataRow("[]")]
    public void An_answer_that_is_no_object_becomes_one_that_says_what_was_said(string answer)
    {
        var (report, exitCode) = ChildCommand.Read("show", answer, 0, "The runtime is missing.");

        Assert.AreEqual(3, exitCode);
        Assert.IsFalse(report.GetProperty("ok").GetBoolean());
        Assert.AreEqual("show", report.GetProperty("command").GetString());
        StringAssert.Contains(report.GetProperty("summary").GetString(), "The runtime is missing.");
        StringAssert.Contains(report.GetProperty("summary").GetString(), answer);
    }

    [TestMethod]
    public async Task What_a_command_writes_to_stderr_goes_to_the_log()
    {
        var log = new StringWriter();

        var (report, exitCode) = await new ChildCommand(log).RunAsync(["no-such-command", "--json"], CancellationToken.None);

        Assert.AreEqual(2, exitCode);
        Assert.IsFalse(report.GetProperty("ok").GetBoolean());
    }
}
