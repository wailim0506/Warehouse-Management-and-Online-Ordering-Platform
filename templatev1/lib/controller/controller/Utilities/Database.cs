using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace LMCIS.controller.Utilities
{
    public class Database : IDisposable, IDatabase
    {
        private readonly MySqlConnection _connection;
        private MySqlTransaction _transaction;

        public Database(string connectionString = null)
        {
            _connection = connectionString == null
                ? (MySqlConnection)OpenFirstAvailableConnection(Configuration.GetDataBaseConnectionStringsList(),
                    candidate => new MySqlConnection(candidate))
                : new MySqlConnection(connectionString);
            try
            {
                if (connectionString != null) _connection.Open();
                new Log();
            }
            catch
            {
                _connection.Dispose();
                throw;
            }
        }

        internal static DbConnection OpenFirstAvailableConnection(IEnumerable<string> connectionStrings,
            Func<string, DbConnection> createConnection)
        {
            if (connectionStrings == null) throw new ArgumentNullException(nameof(connectionStrings));
            if (createConnection == null) throw new ArgumentNullException(nameof(createConnection));

            foreach (var connectionString in connectionStrings)
            {
                DbConnection connection = null;
                try
                {
                    connection = createConnection(connectionString);
                    connection.Open();
                    return connection;
                }
                catch (Exception)
                {
                    try
                    {
                        connection?.Dispose();
                    }
                    catch (Exception)
                    {
                        // A failed candidate must not prevent trying the remaining endpoints.
                    }
                }
            }

            throw new Exception("No valid connection string found.");
        }

        public void Dispose()
        {
            _connection?.Close();
            _connection?.Dispose();
        }

        public void ExecuteInTransaction(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (_transaction != null)
                throw new InvalidOperationException("Nested database transactions are not supported.");

            using (var transaction = _connection.BeginTransaction())
            {
                _transaction = transaction;
                try
                {
                    action();
                    transaction.Commit();
                }
                catch
                {
                    try
                    {
                        transaction.Rollback();
                    }
                    catch (Exception rollbackError)
                    {
                        // Preserve the operation's original error if the connection was lost.
                        Log.LogException(rollbackError, "Database rollback");
                    }
                    throw;
                }
                finally
                {
                    _transaction = null;
                }
            }
        }

        public object ExecuteScalarCommand(string sqlQuery, Dictionary<string, object> queryParameters)
        {
            return ExecuteCommandCore("ExecuteScalarCommand", sqlQuery, queryParameters,
                command => command.ExecuteScalar());
        }

        // Execute a non-query command and return the number of affected rows
        public virtual void ExecuteNonQueryCommand(string sqlQuery, Dictionary<string, object> queryParameters)
        {
            ExecuteCommandCore("ExecuteNonQueryCommand", sqlQuery, queryParameters,
                command => command.ExecuteNonQuery());
        }

        public MySqlDataReader ExecuteReaderCommand(string sqlQuery, Dictionary<string, object> queryParameters)
        {
            return (MySqlDataReader)ExecuteCommandCore("ExecuteReaderCommand", sqlQuery, queryParameters,
                command => command.ExecuteReader());
        }

        public object ExecuteCommand(string sqlQuery, Dictionary<string, object> queryParameters,
            Func<MySqlCommand, object> execute)
        {
            if (execute == null) throw new ArgumentNullException(nameof(execute));
            return ExecuteCommandCore("ExecuteCommand", sqlQuery, queryParameters, execute);
        }

        private object ExecuteCommandCore(string operation, string sqlQuery,
            Dictionary<string, object> queryParameters, Func<MySqlCommand, object> execute)
        {
            return ExecuteWithDiagnostics(operation, () =>
            {
                using (var command = CreateCommand(sqlQuery, queryParameters))
                {
                    try
                    {
                        return execute(command);
                    }
                    catch (Exception ex)
                    {
                        Log.LogException(ex, "Database");
                        throw new InvalidOperationException("Database command failed.", ex);
                    }
                }
            });
        }

        public MySqlCommand CreateCommand(string query, Dictionary<string, object> parameters)
        {
            var command = _connection.CreateCommand();
            command.CommandText = query;
            command.Transaction = _transaction;
            if (parameters != null)
            {
                foreach (var parameter in parameters)
                {
                    command.Parameters.AddWithValue(parameter.Key, parameter.Value ?? DBNull.Value);
                }
            }

            return command;
        }

        public void ExecuteNonQuery(MySqlCommand command)
        {
            ExecuteWithDiagnostics("ExecuteNonQuery", () =>
            {
                if (command == null) throw new ArgumentNullException(nameof(command));
                if (command.Connection != _connection)
                    throw new ArgumentException("The command must use this database connection.", nameof(command));
                command.Transaction = _transaction;
                command.ExecuteNonQuery();
                return true;
            });
        }

        public virtual DataTable ExecuteDataTable(string sqlQuery, Dictionary<string, object> queryParameters)
        {
            return (DataTable)ExecuteCommandCore("ExecuteDataTable", sqlQuery, queryParameters, command =>
            {
                using (var reader = command.ExecuteReader())
                {
                    var table = new DataTable();
                    table.Load(reader);
                    return table;
                }
            });
        }

        public DataTable ExecuteDataTable(string sqlQuery)
        {
            return ExecuteDataTable(sqlQuery, null);
        }

        // Execute a scalar command and return the result
        public object ExecuteScalar(string sqlCmd)
        {
            return ExecuteWithDiagnostics("ExecuteScalar", () =>
            {
                using (var command = CreateCommand(sqlCmd, null)) return command.ExecuteScalar();
            });
        }

        // Execute a scalar command and return the result as a string
        public string ExecuteScalarCommand(string sqlQuery)
        {
            return ExecuteWithDiagnostics("ExecuteScalarCommand", () =>
            {
                using (var command = CreateCommand(sqlQuery, null)) return command.ExecuteScalar().ToString();
            });
        }

        private static T ExecuteWithDiagnostics<T>(string operation, Func<T> action)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var result = action();
                stopwatch.Stop();
                Log.LogMessage(LogLevel.Debug, "Database",
                    $"Database operation={operation} status=success elapsedMs={stopwatch.ElapsedMilliseconds}");
                return result;
            }
            catch
            {
                stopwatch.Stop();
                Log.LogMessage(LogLevel.Debug, "Database",
                    $"Database operation={operation} status=failure elapsedMs={stopwatch.ElapsedMilliseconds}");
                throw;
            }
        }
    }
}
