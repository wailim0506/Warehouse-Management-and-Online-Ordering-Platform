using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data;
using LMCIS;
using LMCIS.controller;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    public class DevelopmentAccountTests
    {
        [Fact]
        public void TryGetLogin_ReturnsConfiguredCredentialsOnlyWhenDevelopmentModeIsEnabled()
        {
            var settings = new NameValueCollection
            {
                ["DemoLogin.SalesManager.UserId"] = "configured-user",
                ["DemoLogin.SalesManager.Password"] = "configured-password"
            };

            Assert.True(DevelopmentAccounts.TryGetLogin(settings, "SalesManager", true, out var login));
            Assert.Equal("configured-user", login.UserId);
            Assert.Equal("configured-password", login.Password);

            Assert.False(DevelopmentAccounts.TryGetLogin(settings, "SalesManager", false, out login));
            Assert.Null(login);
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("configured-user", null)]
        [InlineData(null, "configured-password")]
        [InlineData(" ", "configured-password")]
        [InlineData("configured-user", " ")]
        public void TryGetLogin_RejectsMissingOrBlankCredentialValues(string username, string password)
        {
            var settings = new NameValueCollection
            {
                ["DemoLogin.Storeman.UserId"] = username,
                ["DemoLogin.Storeman.Password"] = password
            };

            Assert.False(DevelopmentAccounts.TryGetLogin(settings, "Storeman", true, out var login));
            Assert.Null(login);
        }

        [Fact]
        public void TryGetLogin_RejectsUnknownRole()
        {
            var settings = new NameValueCollection
            {
                ["DemoLogin.Unlisted.UserId"] = "configured-user",
                ["DemoLogin.Unlisted.Password"] = "configured-password"
            };

            Assert.False(DevelopmentAccounts.TryGetLogin(settings, "Unlisted", true, out var login));
            Assert.Null(login);
        }

        [Fact]
        public void DeveloperToolForgetPassword_IsBlockedWhenDevelopmentModeIsDisabled()
        {
            var database = new DevelopmentAccountDatabase(1);
            using (var devTools = new DevTools(database, () => false))
            {
                Assert.False(devTools.DeveloperToolForgetPassword("LMS00001", "new-password"));
            }

            Assert.False(database.UpdateExecuted);
        }

        [Fact]
        public void DevTools_DoesNotDisposeAnInjectedDatabaseEvenWhenDisposedRepeatedly()
        {
            var database = new DevelopmentAccountDatabase(1);
            var devTools = new DevTools(database, () => false);

            devTools.Dispose();
            devTools.Dispose();

            Assert.Equal(0, database.DisposeCount);
        }

        [Fact]
        public void DeveloperToolForgetPassword_RejectsUnsupportedIdWithoutUpdating()
        {
            var database = new DevelopmentAccountDatabase(1);
            using (var devTools = new DevTools(database, () => true))
            {
                Assert.False(devTools.DeveloperToolForgetPassword("BAD00001", "new-password"));
            }

            Assert.False(database.UpdateExecuted);
        }

        [Theory]
        [InlineData("LMS00001", "staff_account", 0, false)]
        [InlineData("LMS00001", "staff_account", 1, true)]
        [InlineData("LMC00001", "customer_account", 1, true)]
        public void DeveloperToolForgetPassword_UsesSingleBoundAccountAndAffectedRowResult(string userId,
            string expectedTable, int affectedRows, bool expectedResult)
        {
            var database = new DevelopmentAccountDatabase(affectedRows);
            using (var devTools = new DevTools(database, () => true))
            {
                Assert.Equal(expectedResult,
                    devTools.DeveloperToolForgetPassword(userId, "new-password"));
            }

            Assert.True(database.UpdateExecuted);
            Assert.Contains("UPDATE " + expectedTable, database.UpdateSql);
            Assert.Equal(userId, database.UpdateParameters["@userID"]);
            Assert.NotEqual("new-password", database.UpdateParameters["@password"]);
            Assert.Equal("SELECT ROW_COUNT()", database.ScalarSql);
        }

        private sealed class DevelopmentAccountDatabase : LMCIS.controller.Utilities.IDatabase
        {
            private readonly int affectedRows;

            public DevelopmentAccountDatabase(int affectedRows)
            {
                this.affectedRows = affectedRows;
            }

            public bool UpdateExecuted { get; private set; }
            public int DisposeCount { get; private set; }
            public string UpdateSql { get; private set; }
            public Dictionary<string, object> UpdateParameters { get; private set; }
            public string ScalarSql { get; private set; }

            public void ExecuteNonQueryCommand(string sqlQuery, Dictionary<string, object> queryParameters)
            {
                UpdateExecuted = true;
                UpdateSql = sqlQuery;
                UpdateParameters = queryParameters;
            }

            public object ExecuteScalarCommand(string sqlQuery, Dictionary<string, object> queryParameters)
            {
                ScalarSql = sqlQuery;
                return affectedRows;
            }

            public void Dispose() { DisposeCount++; }
            public void ExecuteInTransaction(Action action) => action();
            public MySqlDataReader ExecuteReaderCommand(string sqlQuery, Dictionary<string, object> queryParameters) => throw new NotSupportedException();
            public MySqlCommand CreateCommand(string query, Dictionary<string, object> parameters) => throw new NotSupportedException();
            public void ExecuteNonQuery(MySqlCommand command) => throw new NotSupportedException();
            public DataTable ExecuteDataTable(string sqlQuery, Dictionary<string, object> queryParameters) => throw new NotSupportedException();
            public DataTable ExecuteDataTable(string sqlQuery) => throw new NotSupportedException();
            public object ExecuteScalar(string sqlCmd) => throw new NotSupportedException();
            public string ExecuteScalarCommand(string sqlQuery) => throw new NotSupportedException();
            public object ExecuteCommand(string sqlQuery, Dictionary<string, object> queryParameters, Func<MySqlCommand, object> execute) => throw new NotSupportedException();
        }
    }
}
