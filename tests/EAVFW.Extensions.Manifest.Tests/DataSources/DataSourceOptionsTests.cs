using EAVFramework.DataSources;
using EAVFramework.DataSources.PostgreSql;
using EAVFramework.DataSources.SqlServer;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Linq;

namespace EAVFW.Extensions.Manifest.Tests.DataSources
{
    [TestClass]
    public class DataSourceOptionsTests
    {
        [TestMethod]
        public void SqlServerIsUsedWhenNothingIsSaid() =>
            Assert.AreEqual(SqlServerDataSource.Instance, GetDataSource(""));

        [TestMethod]
        public void PostgreSqlIgnoresCaseUnlessToldOtherwise()
        {
            Assert.AreEqual(new PostgreSqlDataSource(CaseInsensitive: true), GetDataSource("--data-source PostgreSql"));
            Assert.AreEqual(new PostgreSqlDataSource(CaseInsensitive: false), GetDataSource("--data-source PostgreSql --case-sensitive"));
        }

        [DataTestMethod]
        [DataRow("--case-sensitive")]
        [DataRow("--data-source Sqlite --connection-string x --case-sensitive")]
        public void CaseSensitiveIsRefusedForOtherDatabases(string arguments)
        {
            var errors = new SQLApplyCommand().Parse(arguments).Errors;

            StringAssert.Contains(errors.Single().Message, "--case-sensitive is for --data-source PostgreSql");
        }

        private static IEAVDataSource GetDataSource(string arguments)
        {
            var options = new DataSourceOptions();
            var command = new Command("test");
            options.AddTo(command);

            return options.GetDataSource(command.Parse(arguments));
        }
    }
}
