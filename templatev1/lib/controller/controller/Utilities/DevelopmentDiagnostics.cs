using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using MySql.Data.MySqlClient;

namespace LMCIS.controller.Utilities
{
    public sealed class DevelopmentDiagnostics
    {
        private readonly Func<IDatabase> _createDatabase;
        private readonly Func<bool> _isDevMode;

        public DevelopmentDiagnostics(Func<IDatabase> createDatabase = null, Func<bool> isDevMode = null)
        {
            _createDatabase = createDatabase ?? CreateBoundedDatabase;
            _isDevMode = isDevMode ?? Configuration.IsDevMode;
        }

        public DiagnosticResult CheckDatabase()
        {
            var timer = Stopwatch.StartNew();
            if (!_isDevMode())
            {
                timer.Stop();
                return Result(false, "Database check is available in development mode only.", timer.ElapsedMilliseconds,
                    DiagnosticCategory.Disabled);
            }

            IDatabase database = null;
            try
            {
                database = _createDatabase();
                if (database == null)
                    return Result(false, "Could not create a database connection.", timer.ElapsedMilliseconds,
                        DiagnosticCategory.ConnectionFailure);

                var response = database.ExecuteScalarCommand("SELECT 1", null);
                if (response == null || Convert.ToInt32(response, CultureInfo.InvariantCulture) != 1)
                    return Result(false, "The database did not respond to the health check.", timer.ElapsedMilliseconds,
                        DiagnosticCategory.QueryFailure);

                return Result(true, "Database connection is healthy.", timer.ElapsedMilliseconds,
                    DiagnosticCategory.Success);
            }
            catch (DatabaseConfigurationException)
            {
                return Result(false, "Database connection is not configured. Set WAREHOUSE_CONNECTION_STRING or a ConnectionString setting.",
                    timer.ElapsedMilliseconds, DiagnosticCategory.ConfigurationFailure);
            }
            catch
            {
                return Result(false, "Database health check failed. Check database availability and connection settings.",
                    timer.ElapsedMilliseconds, database == null ? DiagnosticCategory.ConnectionFailure : DiagnosticCategory.QueryFailure);
            }
            finally
            {
                try { database?.Dispose(); }
                catch { /* Do not expose disposal errors or connection details to the UI. */ }
                timer.Stop();
            }
        }

        private static IDatabase CreateBoundedDatabase()
        {
            var candidates = Configuration.GetDataBaseConnectionStringsList();
            if (candidates == null || candidates.Count == 0) throw new DatabaseConfigurationException();

            Exception lastError = null;
            foreach (var candidate in candidates)
            {
                try
                {
                    var options = new MySqlConnectionStringBuilder(candidate)
                    {
                        ConnectionTimeout = 5,
                        DefaultCommandTimeout = 5
                    };
                    return new Database(options.ConnectionString);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                }
            }

            throw new InvalidOperationException("Database connection failed.", lastError);
        }

        private static DiagnosticResult Result(bool success, string summary, long elapsed, DiagnosticCategory category)
        {
            return new DiagnosticResult
            {
                Success = success,
                Summary = summary,
                ElapsedMilliseconds = elapsed,
                Category = category,
                Details = new[] { category.ToString() }
            };
        }

        private sealed class DatabaseConfigurationException : Exception { }
    }

    public enum DiagnosticCategory
    {
        Success,
        Disabled,
        ConfigurationFailure,
        ConnectionFailure,
        QueryFailure
    }

    public sealed class DiagnosticResult
    {
        public bool Success { get; set; }
        public string Summary { get; set; }
        public long ElapsedMilliseconds { get; set; }
        public IReadOnlyList<string> Details { get; set; }
        public DiagnosticCategory Category { get; set; }
    }
}
