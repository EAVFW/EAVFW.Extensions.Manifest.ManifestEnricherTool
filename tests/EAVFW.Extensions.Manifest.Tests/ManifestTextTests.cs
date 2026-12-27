using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Text;

namespace EAVFW.Extensions.Manifest.Tests
{
    [TestClass]
    public class ManifestTextTests
    {
        private const string Before = "{\n\t// Finance decides \"version\": \"0.0.0\".\n\t\"info\": { \"version\": \"7.0.0\" },\n" +
            "\t\"version\" : /* ours */ \"1.0.9\",  \"date\": \"2024-01-01T00:00:00Z\",\n  \"list\": [1,2 , 3]\n}";

        [DataTestMethod]
        [DataRow("\n", false)]
        [DataRow("\r\n", false)]
        [DataRow("\r\n", true)]
        public void OnlyTheVersionChanges(string newLine, bool hasByteOrderMark)
        {
            var path = Path.GetTempFileName();
            var encoding = new UTF8Encoding(hasByteOrderMark);
            var before = Before.Replace("\n", newLine);

            try
            {
                File.WriteAllText(path, before, encoding);
                ManifestText.SetVersion(path, "1.0.10");

                var expected = Path.GetTempFileName();
                File.WriteAllText(expected, before.Replace("1.0.9", "1.0.10"), encoding);
                CollectionAssert.AreEqual(File.ReadAllBytes(expected), File.ReadAllBytes(path));
                File.Delete(expected);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void AManifestWithoutAVersionIsRefused() =>
            Assert.ThrowsException<InvalidDataException>(() => ManifestText.ReplaceVersion("""{ "entities": { "version": "1.0.0" } }""", "1.0.1"));

        [TestMethod]
        public void CommentsAreFound()
        {
            Assert.IsTrue(ManifestText.HasComments("{ \"a\": 1 // why\n}"));
            Assert.IsFalse(ManifestText.HasComments("""{ "a": "https://example.test" }"""));
        }
    }
}
