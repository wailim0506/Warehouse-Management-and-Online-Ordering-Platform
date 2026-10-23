using System;
using System.Collections.Generic;
using System.Data;
using LMCIS.controller.Utilities;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    public class DevelopmentDiagnosticsTests
    {
        [Fact]
        public void DoesNotCreateConnectionUntilExplicitCheck()
        {
            var factoryCalls = 0;
            var diagnostics = new DevelopmentDiagnostics(() => { factoryCalls++; return new FakeDatabase(); }, () => true);
            Assert.Equal(0, factoryCalls);
        }

        [Fact]
        public void DisabledModeDoesNotCreateDatabase()
        {
            var factoryCalls = 0;
            var result = new DevelopmentDiagnostics(() => { factoryCalls++; return new FakeDatabase(); }, () => false)
                .CheckDatabase();
            Assert.False(result.Success);
            Assert.Equal(0, factoryCalls);
        }

        [Fact]
        public void ExecutesOnlyReadOnlyPingAndDisposesOwnedDatabase()
        {
            var database = new FakeDatabase();
            var result = new DevelopmentDiagnostics(() => database, () => true).CheckDatabase();
            Assert.True(result.Success);
            Assert.Equal("SELECT 1", database.LastQuery);
            Assert.Equal(1, database.QueryCount);
            Assert.Equal(1, database.DisposeCount);
            Assert.InRange(result.ElapsedMilliseconds, 0L, long.MaxValue);
        }

        [Fact]
        public void FailureIsSafeAndOwnedDatabaseIsDisposed()
        {
            var database = new FakeDatabase { Failure = new Exception("secret-password and server=private") };
            var result = new DevelopmentDiagnostics(() => database, () => true).CheckDatabase();
            Assert.False(result.Success);
            Assert.Equal(1, database.DisposeCount);
            Assert.DoesNotContain("secret-password", result.Summary);
            Assert.DoesNotContain("private", result.Summary);
            Assert.DoesNotContain("secret-password", string.Join(" ", result.Details));
            Assert.DoesNotContain("private", string.Join(" ", result.Details));
        }

        private sealed class FakeDatabase : IDatabase
        {
            public string LastQuery;
            public int QueryCount;
            public int DisposeCount;
            public Exception Failure;
            public void Dispose() { DisposeCount++; }
            public object ExecuteScalarCommand(string sqlQuery, Dictionary<string, object> queryParameters)
            {
                LastQuery = sqlQuery;
                QueryCount++;
                if (Failure != null) throw Failure;
                return 1;
            }
            public void ExecuteInTransaction(Action action) => throw new NotImplementedException();
            public void ExecuteNonQueryCommand(string sqlQuery, Dictionary<string, object> queryParameters) => throw new NotImplementedException();
            public MySqlDataReader ExecuteReaderCommand(string sqlQuery, Dictionary<string, object> queryParameters) => throw new NotImplementedException();
            public MySqlCommand CreateCommand(string query, Dictionary<string, object> parameters) => throw new NotImplementedException();
            public void ExecuteNonQuery(MySqlCommand command) => throw new NotImplementedException();
            public DataTable ExecuteDataTable(string sqlQuery, Dictionary<string, object> queryParameters) => throw new NotImplementedException();
            public DataTable ExecuteDataTable(string sqlQuery) => throw new NotImplementedException();
            public object ExecuteScalar(string sqlCmd) => throw new NotImplementedException();
            public string ExecuteScalarCommand(string sqlQuery) => throw new NotImplementedException();
            public object ExecuteCommand(string sqlQuery, Dictionary<string, object> queryParameters, Func<MySqlCommand, object> execute) => throw new NotImplementedException();
        }
    }
}
