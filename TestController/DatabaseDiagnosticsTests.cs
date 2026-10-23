using System;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Logging;
using Xunit;

namespace TestController
{
    [Collection("Logging")]
    public class DatabaseDiagnosticsTests
    {
        [DatabaseFact]
        public void ScalarDiagnosticsContainOperationOutcomeButNeverSqlOrLiteralValues()
        {
            var originalLevel = Log.MinimumLevel;
            var marker = "private-literal-" + Guid.NewGuid().ToString("N");
            try
            {
                Log.MinimumLevel = LogLevel.Debug;
                using (var database = new Database(Environment.GetEnvironmentVariable("WAREHOUSE_TEST_CONNECTION_STRING")))
                {
                    var result = database.ExecuteScalar("SELECT '" + marker + "'");
                    Assert.Equal(marker, result.ToString());
                }

                var entries = Log.ReadRecentEntries(1000);
                Assert.DoesNotContain(entries, entry => entry.Contains(marker));
                Assert.DoesNotContain(entries, entry => entry.Contains("SELECT '" + marker));
                Assert.Contains(entries, entry => entry.Contains("Database operation=ExecuteScalar status=success elapsedMs="));
            }
            finally
            {
                Log.MinimumLevel = originalLevel;
            }
        }
    }
}
