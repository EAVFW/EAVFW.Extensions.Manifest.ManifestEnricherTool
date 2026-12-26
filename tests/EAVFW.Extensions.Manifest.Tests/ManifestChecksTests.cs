using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System.Linq;

namespace EAVFW.Extensions.Manifest.Tests
{
    [TestClass]
    public class ManifestChecksTests
    {
        private const string Entities = """
            {
              "Party": { "collectionSchemaName": "Parties", "attributes": { "Name": {}, "Id": {} } },
              "Customer": { "TPT": "Party", "collectionSchemaName": "Customers", "attributes": { "Zip Code": {}, "Owner": { "type": { "type": "lookup", "referenceType": "Employee" } } } },
              "Employee": { "TPC": "Party", "collectionSchemaName": "Employees", "attributes": {} },
              "Order": {
                "collectionSchemaName": "Orders",
                "attributes": {
                  "Number": {},
                  "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } },
                  "Regarding": { "type": { "type": "polylookup", "inline": true, "referenceTypes": [ "Customer", "Party" ] } }
                }
              }
            }
            """;

        [DataTestMethod]
        [DataRow("Order", "Number")]
        [DataRow("Order", "Customer")]
        [DataRow("Order", "Customer/Zip Code")]
        [DataRow("Order", "Customer/Name")]
        [DataRow("Order", "Customer/Owner/Name")]
        [DataRow("Order", "Regarding")]
        [DataRow("Order", "Regarding/Name")]
        [DataRow("Customer", "Name")]
        [DataRow("Employee", "Name")]
        public void AColumnTheEntityHasIsFine(string entity, string column)
        {
            Assert.AreEqual(0, ManifestChecks.FindUnknownColumns(WithColumn("views", entity, column)).Count());
            Assert.AreEqual(0, ManifestChecks.FindUnknownColumns(WithColumn("forms", entity, column)).Count());
        }

        [DataTestMethod]
        [DataRow("Total", "the entity 'Order' has no attribute 'Total'.")]
        [DataRow("number", "the entity 'Order' has no attribute 'number'. Did you mean 'Number'?")]
        [DataRow("Customer/ZipCode", "the entity 'Customer' has no attribute 'ZipCode'. Did you mean 'Zip Code'?")]
        [DataRow("Buyer/Name", "the entity 'Order' has no attribute 'Buyer'.")]
        public void AnUnknownColumnIsNamed(string column, string reason)
        {
            Assert.AreEqual($"The view 'Main' of the entity 'Order' has the column '{column}', but {reason}",
                ManifestChecks.FindUnknownColumns(WithColumn("views", "Order", column)).Single());
            Assert.AreEqual($"The form 'Main' of the entity 'Order' has the column '{column}', but {reason}",
                ManifestChecks.FindUnknownColumns(WithColumn("forms", "Order", column)).Single());
        }

        [TestMethod]
        public void AManifestWithoutEntitiesIsFine()
        {
            var manifest = JObject.Parse("""{ "version": "1.0.0" }""");

            Assert.AreEqual(0, ManifestChecks.FindUnknownColumns(manifest).Count());
            Assert.AreEqual(0, ManifestChecks.FindEntitiesWithoutTableName(manifest).Count());
        }

        [TestMethod]
        public void EntitiesWithoutTableNameAreFound()
        {
            var manifest = JObject.Parse("""
                { "entities": { "Deal": {}, "Offer": { "collectionSchemaName": null }, "Order": { "collectionSchemaName": "Orders" } } }
                """);

            CollectionAssert.AreEqual(new[] { "Deal", "Offer" }, ManifestChecks.FindEntitiesWithoutTableName(manifest).ToArray());
        }

        private static JObject WithColumn(string kind, string entity, string column)
        {
            var entities = JObject.Parse(Entities);
            entities[entity][kind] = JObject.FromObject(new { Main = new { columns = new JObject { [column] = new JObject() } } });
            return new JObject { ["entities"] = entities };
        }
    }
}
