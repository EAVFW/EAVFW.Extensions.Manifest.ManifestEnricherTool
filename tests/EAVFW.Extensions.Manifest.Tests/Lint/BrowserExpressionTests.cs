using System.Linq;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

[TestClass]
public class BrowserExpressionTests
{
    [TestMethod]
    [DataRow("@equal(formvalue('stage'), 3)", "equal,formvalue")]
    [DataRow("@record()?.owner?['name']", "record")]
    [DataRow("@and( not(empty(formvalue('a'))) , true )", "and,not,empty,formvalue")]
    [DataRow("@concat('it''s ', -1.5, null)", "concat")]
    [DataRow("Hello @{toUpper(formvalue('name'))}, mail me@@{x}", "toUpper,formvalue")]
    [DataRow("@trueName()", "trueName")]
    public void AnExpressionIsRead(string text, string functions)
    {
        Assert.IsTrue(BrowserExpression.IsExpression(text));
        Assert.AreEqual(functions, string.Join(",", BrowserExpression.ReadFunctions(text) ?? ["cannot be read"]));
    }

    [TestMethod]
    [DataRow("@equal(formvalue('stage'), 3")]
    [DataRow("@equal(formvalue('stage), 3)")]
    [DataRow("@greater(formvalue('a') > 3)")]
    [DataRow("@equal(formvalue(\"stage\"), 3)")]
    [DataRow("@equal(1, 2) or more")]
    [DataRow("@equal(1, 2,)")]
    [DataRow("Hello @{toUpper('a')")]
    public void WhatTheBrowserCannotReadIsFound(string text)
    {
        Assert.IsTrue(BrowserExpression.IsExpression(text));
        Assert.IsNull(BrowserExpression.ReadFunctions(text));
    }

    [TestMethod]
    [DataRow("me@example.test")]
    [DataRow("@@{name}")]
    [DataRow("true")]
    [DataRow(null)]
    public void OtherTextsAreNotExpressions(string text) => Assert.IsFalse(BrowserExpression.IsExpression(text));
}
