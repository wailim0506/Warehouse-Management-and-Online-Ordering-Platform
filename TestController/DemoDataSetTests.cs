using System;
using System.Data;
using System.Linq;
using LMCIS.controller.Development;
using Xunit;

namespace TestController
{
    public sealed class DemoDataSetTests
    {
        [Fact]
        public void LoadDefault_ProvidesEightSyntheticRolesAndFixtureTables()
        {
            var data = DemoDataSet.LoadDefault(new DateTime(2026, 10, 23));

            Assert.Equal(1, data.Version);
            Assert.Equal(8, data.Accounts.Count);
            Assert.Contains(data.Accounts, account => account.Role == "Customer" && account.UserId == "LMC00001" && account.AccountId == "CA00001");
            Assert.Contains(data.Accounts, account => account.Role == "LmCustomer" && account.UserId == "LMC00002" && account.AccountId == "CA00002");
            Assert.Equal(new[] { "SalesManager", "Storeman", "DepartmentManager", "Delivery", "GoodsInward", "OrderClerk" },
                data.Accounts.Skip(2).Select(account => account.Role));
            Assert.Equal(new DateTime(2026, 10, 20), (DateTime)data.GetTable("customer").Rows[0]["joinDate"]);
        }

        [Fact]
        public void GetTable_ReturnsFreshSnapshotsAndMapsNullToDbNull()
        {
            var data = DemoDataSet.LoadDefault(new DateTime(2026, 10, 23));
            var first = data.GetTable("customer");
            first.Rows[0]["firstName"] = "mutated";
            var second = data.GetTable("customer");

            Assert.Equal("Alex", second.Rows[0]["firstName"]);
            Assert.Equal(DBNull.Value, second.Rows[0]["imageID"]);
        }

        [Fact]
        public void Load_ResolvesDateAndFeedbackTokensAndPreservesPasswordMarker()
        {
            var data = DemoDataSet.Load("{\"version\":1,\"accounts\":[],\"tables\":{\"probe\":[{\"date\":\"$today-3\",\"feedback\":\"$feedbackId\",\"password\":\"$passwordHash\",\"nullable\":null}]}}",
                new DateTime(2026, 10, 23));
            var row = data.GetTable("probe").Rows[0];

            Assert.Equal(new DateTime(2026, 10, 20), row["date"]);
            Assert.Equal("FB26001", row["feedback"]);
            Assert.Equal("$passwordHash", row["password"]);
            Assert.Equal(DBNull.Value, row["nullable"]);
        }


        [Fact]
        public void DefaultFixture_ContainsApplicationRoleTitlesAndEveryNotificationTemplate()
        {
            var data = DemoDataSet.LoadDefault(new DateTime(2026, 10, 23));
            var staff = data.GetTable("staff");
            var expectedTitles = new[] { "Sales Manager", "Storeman", "Manager", "Deliverman", "Goods Inward Staff", "Order Processing Clerk" };
            for (var i = 0; i < expectedTitles.Length; i++)
            {
                Assert.Equal("LMS0000" + (i + 1), staff.Rows[i]["staffID"]);
                Assert.Equal(expectedTitles[i], staff.Rows[i]["jobTitle"]);
                Assert.Equal(new DateTime(1990, 1, 1), Convert.ToDateTime(staff.Rows[i]["dateOfBirth"], System.Globalization.CultureInfo.InvariantCulture));
            }

            var messages = data.GetTable("message");
            Assert.Equal(7, messages.Rows.Count);
            var contents = messages.Rows.Cast<DataRow>().ToDictionary(row => row["msgID"].ToString(), row => row["content"].ToString());
            Assert.Contains("[SP]", contents["MSG01"]); Assert.Contains("[Qty]", contents["MSG01"]);
            Assert.Contains("[OID]", contents["MSG02"]); Assert.Contains("[S]", contents["MSG02"]);
            Assert.Contains("[OID]", contents["MSG03"]); Assert.Contains("[OD]", contents["MSG03"]);
            Assert.Contains("[OID]", contents["MSG04"]); Assert.Contains("[PN]", contents["MSG04"]);
            Assert.Contains("[NS]", contents["MSG05"]); Assert.Contains("[NC]", contents["MSG05"]);
            Assert.Contains("[OID]", contents["MSG06"]); Assert.Contains("[SA]", contents["MSG06"]);
            Assert.Contains("[IID]", contents["MSG07"]);
        }

        [Fact]
        public void DefaultSchema_HasNoSeedStatementsOrPrivilegedDefiner()
        {
            var sql = DemoDataSet.LoadDefault().SchemaSql;
            Assert.False(sql.IndexOf("INSERT INTO", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.False(sql.IndexOf("CREATE DATABASE", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.False(sql.IndexOf("DEFINER", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.True(sql.IndexOf("SQL SECURITY INVOKER", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Theory]
        [InlineData("[1,2]")]
        [InlineData("{\"nested\":1}")]
        public void RejectsNonScalarDatabaseCellValues(string value)
        {
            var json = "{\"version\":1,\"accounts\":[],\"tables\":{\"probe\":[{\"value\":" + value + "}]}}";
            Assert.Throws<FormatException>(() => DemoDataSet.Load(json));
        }
    }
}
