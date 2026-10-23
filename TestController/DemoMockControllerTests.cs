using System;
using System.Data;
using System.Linq;
using LMCIS.controller;
using LMCIS.controller.Development;
using Xunit;

namespace TestController
{
    public class DemoMockControllerTests
    {
        [Theory]
        [InlineData("Customer", "LMC00001", false, "Order Management")]
        [InlineData("LmCustomer", "LMC00002", true, "Order Management")]
        [InlineData("SalesManager", "LMS00001", false, "Order Management")]
        [InlineData("Storeman", "LMS00002", false, "Order Management")]
        [InlineData("DepartmentManager", "LMS00003", false, "User Management")]
        [InlineData("Delivery", "LMS00004", false, "Order Management")]
        [InlineData("GoodsInward", "LMS00005", false, "Stock Management")]
        [InlineData("OrderClerk", "LMS00006", false, "Order Management")]
        public void FixtureSupportsNormalAuthenticationAndRoleNavigationOffline(
            string role, string userId, bool isLm, string firstAction)
        {
            var data = DemoDataSet.LoadDefault(new DateTime(2026, 10, 23));
            var demoAccount = Assert.Single(data.Accounts, a => a.Role == role);
            Assert.Equal(userId, demoAccount.UserId);
            var customer = userId.StartsWith("LMC", StringComparison.Ordinal);
            var accounts = data.GetTable(customer ? "customer_account" : "staff_account");
            var users = data.GetTable(customer ? "customer" : "staff");
            var idColumn = customer ? "customerID" : "staffID";
            var accountColumn = customer ? "customerAccountID" : "staffAccountID";
            var accountRow = accounts.Rows.Cast<DataRow>().Single(r => (string)r[idColumn] == userId);
            accountRow["password"] = BCrypt.Net.BCrypt.HashPassword("DemoTest!2026", 4);
            var user = users.Rows.Cast<DataRow>().Single(r => (string)r[idColumn] == userId);
            var db = new RecordingDatabase();
            db.Query = (sql, parameters) =>
            {
                if (sql.StartsWith("SELECT password, status", StringComparison.Ordinal))
                {
                    Assert.Equal(userId, parameters["@uid"]);
                    var result = accounts.Clone();
                    result.ImportRow(accountRow);
                    return result;
                }
                if (sql.StartsWith("SELECT isLM", StringComparison.Ordinal))
                {
                    var result = new DataTable();
                    result.Columns.Add("isLM");
                    if (customer) result.Rows.Add(accountRow["isLM"]);
                    return result;
                }
                if (sql.Contains(" AS accountID"))
                {
                    var result = new DataTable();
                    result.Columns.Add("accountID");
                    result.Columns.Add("firstName");
                    result.Columns.Add("lastName");
                    result.Rows.Add(accountRow[accountColumn], user["firstName"], user["lastName"]);
                    return result;
                }
                if (sql.StartsWith("SELECT permissionID", StringComparison.Ordinal))
                {
                    Assert.Equal(userId, parameters["@staffID"]);
                    var permissions = data.GetTable("staff_account_permission");
                    var result = permissions.Clone();
                    foreach (DataRow row in permissions.Rows)
                        if ((string)row["staffAccountID"] == demoAccount.AccountId) result.ImportRow(row);
                    return result;
                }
                throw new InvalidOperationException("Unexpected fixture query.");
            };
            var controller = new AccountController(db);
            var ui = new UIController(controller, db);

            Assert.True(controller.Login(userId, "DemoTest!2026", ui));
            Assert.Equal(userId, controller.GetUid());
            Assert.Equal(isLm, controller.GetIsLm());
            Assert.Equal(firstAction, (string)ui.showFun().btn1value);
            Assert.True((bool)ui.showFun().btn1show);
            Assert.Empty(db.Commands);
            Assert.False(controller.Login(userId, "Wrong!2026", ui));
            Assert.Null(controller.GetUid());
        }
    }
}
