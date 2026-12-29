using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LMCIS.controller.Utilities;
using MySql.Data.MySqlClient;

namespace LMCIS.controller.Development
{
    public sealed class DemoSeedResult
    {
        public bool Created { get; internal set; }
        public string DatabaseName { get; internal set; }
        public IReadOnlyDictionary<string, int> RowCounts { get; internal set; }
        public int Version { get; internal set; }
    }

    public sealed class DemoDatabaseSeeder
    {
        private const int MaxPasswordBytes = 72;
        private const int MinPasswordCharacters = 8;
        private const int MaxConnectionTimeoutSeconds = 10;
        private const string MarkerTable = "warehouse_demo_seed";
        private static readonly Regex DatabaseNamePattern = new Regex(
            @"\Awarehouse_demo(?:_[a-z0-9_]+)?\z", RegexOptions.CultureInvariant);

        public static DemoSeedResult Initialize(string serverConnectionString, string databaseName,
            string password, DateTime? referenceDate = null)
        {
            return InitializeWithSchema(serverConnectionString, databaseName, password, referenceDate, null);
        }

        internal static DemoSeedResult InitializeWithSchema(string serverConnectionString, string databaseName,
            string password, DateTime? referenceDate, string schemaSql)
        {
            ValidateDatabaseName(databaseName);
            ValidatePassword(password);
            if (string.IsNullOrWhiteSpace(serverConnectionString))
                throw new ArgumentException("A server connection string is required.", "serverConnectionString");

            MySqlConnectionStringBuilder options;
            try
            {
                options = new MySqlConnectionStringBuilder(serverConnectionString)
                {
                    Database = string.Empty,
                    Pooling = false,
                    ConnectionTimeout = MaxConnectionTimeoutSeconds,
                    DefaultCommandTimeout = 60
                };
            }
            catch (Exception exception)
            {
                throw new ArgumentException("The server connection string is invalid.", "serverConnectionString", exception);
            }

            var data = DemoDataSet.LoadDefault(referenceDate);
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
            var createdByThisCall = false;
            try
            {
                using (var admin = new MySqlConnection(options.ConnectionString))
                {
                    admin.Open();
                    try
                    {
                        using (var command = admin.CreateCommand())
                        {
                            command.CommandText = "CREATE DATABASE `" + databaseName + "` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci";
                            command.ExecuteNonQuery();
                            createdByThisCall = true;
                        }
                    }
                    catch (MySqlException exception) when (exception.Number == 1007)
                    {
                        return ReadExistingOwnedDatabase(options, databaseName, data.Version, data.Tables);
                    }
                }

                options.Database = databaseName;
                using (var connection = new MySqlConnection(options.ConnectionString))
                {
                    connection.Open();
                    new MySqlScript(connection, schemaSql ?? data.SchemaSql).Execute();
                    new MySqlScript(connection, DemoDataSet.DiscountMigrationSql).Execute();
                    CreateMarkerTable(connection);
                    var rowCounts = Seed(connection, data, passwordHash);
                    return new DemoSeedResult
                    {
                        Created = true,
                        DatabaseName = databaseName,
                        RowCounts = rowCounts,
                        Version = data.Version
                    };
                }
            }
            catch (Exception exception)
            {
                if (createdByThisCall)
                    TryDropCreatedDatabase(options, databaseName);
                throw new InvalidOperationException("The demo database could not be initialized.", exception);
            }
        }

        public static void ValidateDatabaseName(string databaseName)
        {
            if (string.IsNullOrEmpty(databaseName) || databaseName.Length > 64 || !DatabaseNamePattern.IsMatch(databaseName))
                throw new ArgumentException("Database name must use the warehouse_demo namespace.", "databaseName");
        }

        private static void ValidatePassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordCharacters ||
                Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes ||
                !new Validator().IsValidPassword(password))
                throw new ArgumentException("Password is not valid for demo accounts.", "password");
        }

        private static DemoSeedResult ReadExistingOwnedDatabase(MySqlConnectionStringBuilder options,
            string databaseName, int expectedVersion, IReadOnlyList<DemoTable> tables)
        {
            options.Database = databaseName;
            using (var connection = new MySqlConnection(options.ConnectionString))
            {
                connection.Open();
                if (!TableExists(connection, MarkerTable))
                    throw new InvalidOperationException("The existing database is not a supported demo database.");

                int version;
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT version FROM `" + MarkerTable + "` LIMIT 1";
                    var value = command.ExecuteScalar();
                    if (value == null || value == DBNull.Value)
                        throw new InvalidOperationException("The existing database has no valid demo ownership marker.");
                    version = Convert.ToInt32(value);
                }
                if (version != expectedVersion)
                    throw new InvalidOperationException("The existing demo database uses an unsupported seed version.");

                return new DemoSeedResult
                {
                    Created = false,
                    DatabaseName = databaseName,
                    RowCounts = ReadRowCounts(connection, tables),
                    Version = version
                };
            }
        }

        private static bool TableExists(MySqlConnection connection, string tableName)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = @name";
                command.Parameters.AddWithValue("@name", tableName);
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        private static void CreateMarkerTable(MySqlConnection connection)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "CREATE TABLE `" + MarkerTable + "` (version INT NOT NULL PRIMARY KEY) ENGINE=InnoDB";
                command.ExecuteNonQuery();
            }
        }

        private static IReadOnlyDictionary<string, int> Seed(MySqlConnection connection, DemoDataSet data, string passwordHash)
        {
            var rowCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var transaction = connection.BeginTransaction())
            {
                foreach (var table in data.Tables)
                {
                    var count = 0;
                    foreach (var row in table.Rows)
                    {
                        var columns = row.Keys.ToList();
                        var parameters = columns.Select((column, index) => "@p" + index).ToList();
                        var sql = "INSERT INTO " + QuoteIdentifier(table.Name) + " (" +
                            string.Join(", ", columns.Select(QuoteIdentifier)) + ") VALUES (" + string.Join(", ", parameters) + ")";
                        using (var command = new MySqlCommand(sql, connection, transaction))
                        {
                            for (var index = 0; index < columns.Count; index++)
                            {
                                var value = row[columns[index]];
                                if (value is string text && text == "$passwordHash") value = passwordHash;
                                command.Parameters.AddWithValue(parameters[index], value ?? DBNull.Value);
                            }
                            count += command.ExecuteNonQuery();
                        }
                    }
                    rowCounts[table.Name] = count;
                }

                // Both foreign keys can be satisfied after staff and courier rows exist.
                using (var courierLinks = new MySqlCommand(
                    "UPDATE staff s JOIN deliverman d ON d.staffID = s.staffID " +
                    "SET s.delivermanID = d.delivermanID WHERE s.delivermanID IS NULL", connection, transaction))
                {
                    courierLinks.ExecuteNonQuery();
                }

                using (var marker = new MySqlCommand("INSERT INTO `" + MarkerTable + "` (version) VALUES (@version)", connection, transaction))
                {
                    marker.Parameters.AddWithValue("@version", data.Version);
                    marker.ExecuteNonQuery();
                }
                transaction.Commit();
            }
            return rowCounts;
        }

        private static IReadOnlyDictionary<string, int> ReadRowCounts(MySqlConnection connection, IReadOnlyList<DemoTable> tables)
        {
            var rowCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var table in tables)
            {
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT COUNT(*) FROM " + QuoteIdentifier(table.Name);
                    rowCounts[table.Name] = Convert.ToInt32(command.ExecuteScalar());
                }
            }
            return rowCounts;
        }

        private static string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier) || identifier.Any(character => !(char.IsLetterOrDigit(character) || character == '_')))
                throw new InvalidOperationException("Demo data contains an invalid SQL identifier.");
            return "`" + identifier + "`";
        }

        private static void TryDropCreatedDatabase(MySqlConnectionStringBuilder options, string databaseName)
        {
            try
            {
                options.Database = string.Empty;
                using (var connection = new MySqlConnection(options.ConnectionString))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "DROP DATABASE `" + databaseName + "`";
                        command.ExecuteNonQuery();
                    }
                }
            }
            catch
            {
                // Preserve the original initialization error. The cleanup is scoped to a schema created above.
            }
        }
    }
}
