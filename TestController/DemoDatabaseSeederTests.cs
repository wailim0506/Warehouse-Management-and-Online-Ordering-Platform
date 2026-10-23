using System;
using System.Collections.Generic;
using System.Linq;
using LMCIS.controller.Development;
using LMCIS.controller.Utilities;
using LMCIS.controller;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    public class DemoDatabaseSeederTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("warehouse_demo; DROP DATABASE mysql")]
        [InlineData("warehouse_demo_test-")]
        [InlineData("Warehouse_demo")]
        [InlineData("warehouse_demo\n")]
        [InlineData("warehouse_demo_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
        public void RejectsDatabaseNamesOutsideTheDemoNamespace(string databaseName)
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.ValidateDatabaseName(databaseName));
        }

        [Fact]
        public void RejectsBlankPasswordBeforeAttemptingToConnect()
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", "  "));
        }

        [Fact]
        public void RejectsOverlongPasswordBeforeAttemptingToConnect()
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", new string('x', 257)));
        }

        [Fact]
        public void RejectsPasswordsThatAreTooShortForDemoAccounts()
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", "abcD!12"));
        }

        [Fact]
        public void RejectsPasswordOverBcryptUtf8ByteLimitBeforeAttemptingToConnect()
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", new string('x', 73)));
        }

        [Fact]
        public void RejectsPasswordThatApplicationLoginValidatorWouldReject()
        {
            Assert.False(new Validator().IsValidPassword("Warehouse select Demo 2026"));
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", "Warehouse select Demo 2026"));
        }

        [Fact]
        public void AcceptsPasswordAtBcryptUtf8ByteLimitBeforeAttemptingToConnect()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.Initialize(
                "Server=127.0.0.1;Port=1;Uid=demo;Pwd=demo;", "warehouse_demo_test_offline", new string('x', 72)));
            Assert.IsType<MySqlException>(exception.InnerException);

            var badConnection = Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", new string('x', 72)));
            Assert.Equal("serverConnectionString", badConnection.ParamName);
        }

        [Fact]
        public void MeasuresBcryptLimitInUtf8Bytes()
        {
            Assert.Throws<ArgumentException>(() => DemoDatabaseSeeder.Initialize(
                "this is not a connection string", "warehouse_demo_test_offline", new string('界', 25)));
            var exception = Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.Initialize(
                "Server=127.0.0.1;Port=1;Uid=demo;Pwd=demo;", "warehouse_demo_test_offline", new string('界', 24)));
            Assert.IsType<MySqlException>(exception.InnerException);
        }

        [DatabaseFact]
        public void CreatesAnOwnedSchemaWithAllAccountsAndRelationshipsAndRerunPreservesEdits()
        {
            const string password = "WarehouseDemo!2026";
            using (var fixture = new DemoSchemaFixture())
            {
                var seeded = DemoDatabaseSeeder.Initialize(fixture.ServerConnectionString, fixture.Name, password,
                    new DateTime(2026, 10, 1));
                fixture.TrackDatabase();
                Assert.True(seeded.Created);
                Assert.Equal(fixture.Name, seeded.DatabaseName);
                var source = DemoDataSet.LoadDefault(new DateTime(2026, 10, 1));
                Assert.Equal(source.Version, seeded.Version);

                using (var db = new Database(fixture.DatabaseConnectionString))
                {
                    Assert.Equal(source.Tables.Count, seeded.RowCounts.Count);
                    foreach (var table in source.Tables)
                        Assert.Equal(table.Rows.Count, seeded.RowCounts[table.Name]);
                    Assert.Equal(0, Convert.ToInt32(db.ExecuteScalarCommand(
                        "SELECT COUNT(*) FROM order_line l LEFT JOIN order_ o ON o.orderID=l.orderID WHERE o.orderID IS NULL", null)));
                    Assert.Equal(0, Convert.ToInt32(db.ExecuteScalarCommand(
                        "SELECT COUNT(*) FROM order_line l LEFT JOIN product p ON p.partNumber=l.partNumber WHERE p.partNumber IS NULL", null)));

                    foreach (var account in source.Accounts)
                    {
                        var controller = new AccountController(db);
                        var ui = new UIController(controller, db);
                        Assert.True(controller.Login(account.UserId, password, ui), "Failed demo login: " + account.UserId);
                        Assert.Equal(account.UserId, controller.GetUid());
                        Assert.False(string.IsNullOrWhiteSpace(controller.GetLog()));
                        Assert.NotEqual(default(DateTime), controller.GetPwdChange());
                        Assert.NotNull(controller.GetMessage());
                        if (account.UserId == "LMS00004") Assert.True(controller.CheckIsDeliverman());
                    }

                    var deliveryAccount = source.Accounts.Single(account => account.Role == "Delivery");
                    var courier = source.GetTable("deliverman").Rows[0];
                    var delivery = new delivermanOrderListController(db);
                    Assert.Equal(courier["delivermanID"].ToString(), delivery.getDelivermanID(deliveryAccount.UserId));
                    Assert.NotEmpty(delivery.getAllOrder(deliveryAccount.UserId, "Nearest Dates").Rows.Cast<System.Data.DataRow>());
                    Assert.NotEmpty(delivery.GetAllFinishedOrder(deliveryAccount.UserId, "Nearest Dates").Rows.Cast<System.Data.DataRow>());
                    var shipping = source.GetTable("shipping_detail").Rows[0];
                    var courierDetails = new viewOrderController(db).GetDelivermanDetail(shipping["orderID"].ToString());
                    Assert.Equal(3, courierDetails.Length);
                    Assert.All(courierDetails, value => Assert.False(string.IsNullOrWhiteSpace(value)));

                    var catalog = new spareListController(db).getAllPart();
                    Assert.NotEmpty(catalog.Rows.Cast<System.Data.DataRow>());
                    Assert.Contains("price", catalog.Columns.Cast<System.Data.DataColumn>().Select(column => column.ColumnName));

                    var invalidController = new AccountController(db);
                    Assert.False(invalidController.Login(source.Accounts[0].UserId, "WrongWarehouse!2026",
                        new UIController(invalidController, db)));

                    db.ExecuteNonQueryCommand("UPDATE product SET onSaleQty=onSaleQty+7 WHERE partNumber=(SELECT partNumber FROM (SELECT partNumber FROM product ORDER BY partNumber LIMIT 1) p)", null);
                }

                var valueAfterEdit = Convert.ToInt32(Scalar(fixture.DatabaseConnectionString,
                    "SELECT onSaleQty FROM product ORDER BY partNumber LIMIT 1"));
                var passwordHash = Convert.ToString(Scalar(fixture.DatabaseConnectionString,
                    "SELECT Password FROM customer_account ORDER BY customerAccountID LIMIT 1"));
                var rerun = DemoDatabaseSeeder.Initialize(fixture.ServerConnectionString, fixture.Name, "Different!Password9");
                Assert.False(rerun.Created);
                Assert.Equal(valueAfterEdit, Convert.ToInt32(Scalar(fixture.DatabaseConnectionString,
                    "SELECT onSaleQty FROM product ORDER BY partNumber LIMIT 1")));
                Assert.Equal(passwordHash, Convert.ToString(Scalar(fixture.DatabaseConnectionString,
                    "SELECT Password FROM customer_account ORDER BY customerAccountID LIMIT 1")));
            }
        }

        [DatabaseFact]
        public void RefusesExistingUnmarkedDatabaseAndPreservesItsRecords()
        {
            using (var fixture = new DemoSchemaFixture())
            {
                fixture.CreateDatabase();
                using (var connection = new MySqlConnection(fixture.DatabaseConnectionString))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "CREATE TABLE keep_me (value INT NOT NULL)";
                        command.ExecuteNonQuery();
                    }
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "INSERT INTO keep_me VALUES (42)";
                        command.ExecuteNonQuery();
                    }
                }

                Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.Initialize(
                    fixture.ServerConnectionString, fixture.Name, "WarehouseDemo!2026"));
                Assert.Equal(42, Convert.ToInt32(Scalar(fixture.DatabaseConnectionString, "SELECT value FROM keep_me")));
            }
        }

        [DatabaseFact]
        public void DropsOnlyTheNewSchemaWhenSchemaCreationFails()
        {
            using (var fixture = new DemoSchemaFixture())
            {
                Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.InitializeWithSchema(
                    fixture.ServerConnectionString, fixture.Name, "WarehouseDemo!2026", null, "CREATE TABLE broken ("));
                Assert.False(fixture.DatabaseExists());
            }
        }

        [DatabaseFact]
        public void RefusesUnsupportedOwnershipMarkerAndPreservesExistingRecords()
        {
            using (var fixture = new DemoSchemaFixture())
            {
                fixture.CreateDatabase();
                using (var connection = new MySqlConnection(fixture.DatabaseConnectionString))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "CREATE TABLE warehouse_demo_seed (version INT NOT NULL PRIMARY KEY) ENGINE=InnoDB";
                        command.ExecuteNonQuery();
                    }
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "INSERT INTO warehouse_demo_seed VALUES (999)";
                        command.ExecuteNonQuery();
                    }
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "CREATE TABLE keep_me (value INT NOT NULL)";
                        command.ExecuteNonQuery();
                    }
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "INSERT INTO keep_me VALUES (42)";
                        command.ExecuteNonQuery();
                    }
                }

                Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.Initialize(
                    fixture.ServerConnectionString, fixture.Name, "WarehouseDemo!2026"));
                Assert.Equal(42, Convert.ToInt32(Scalar(fixture.DatabaseConnectionString, "SELECT value FROM keep_me")));
            }
        }

        [DatabaseFact]
        public void SeedInsertFailureRemovesOnlyTheNewDatabaseAndIgnoresTheConnectionDatabase()
        {
            using (var existing = new DemoSchemaFixture())
            using (var target = new DemoSchemaFixture())
            {
                existing.CreateDatabase();
                using (var connection = new MySqlConnection(existing.DatabaseConnectionString))
                using (var command = connection.CreateCommand())
                {
                    connection.Open();
                    command.CommandText = "CREATE TABLE keep_me (value INT NOT NULL)";
                    command.ExecuteNonQuery();
                    command.CommandText = "INSERT INTO keep_me VALUES (42)";
                    command.ExecuteNonQuery();
                }

                target.TrackDatabase();
                var schema = DemoDataSet.LoadDefault().SchemaSql +
                    "\nCREATE TRIGGER fail_demo_order BEFORE INSERT ON order_ FOR EACH ROW " +
                    "SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Injected seed failure';";
                var failure = Assert.Throws<InvalidOperationException>(() => DemoDatabaseSeeder.InitializeWithSchema(
                    existing.DatabaseConnectionString, target.Name, "WarehouseDemo!2026", null, schema));

                Assert.Equal(1644, Assert.IsType<MySqlException>(failure.InnerException).Number);
                Assert.False(target.DatabaseExists());
                Assert.Equal(42, Convert.ToInt32(Scalar(existing.DatabaseConnectionString, "SELECT value FROM keep_me")));
            }
        }

        private static object Scalar(string connectionString, string sql)
        {
            using (var connection = new MySqlConnection(connectionString))
            using (var command = new MySqlCommand(sql, connection))
            {
                connection.Open();
                return command.ExecuteScalar();
            }
        }

        private sealed class DemoSchemaFixture : IDisposable
        {
            private readonly MySqlConnection admin;
            private bool created;

            public string Name { get; } = "warehouse_demo_test_" + Guid.NewGuid().ToString("N");
            public string ServerConnectionString { get; }
            public string DatabaseConnectionString { get; }

            public DemoSchemaFixture()
            {
                var options = new MySqlConnectionStringBuilder(Environment.GetEnvironmentVariable("WAREHOUSE_TEST_CONNECTION_STRING"))
                {
                    Database = string.Empty,
                    Pooling = false,
                    ConnectionTimeout = 5,
                    DefaultCommandTimeout = 15
                };
                ServerConnectionString = options.ConnectionString;
                options.Database = Name;
                DatabaseConnectionString = options.ConnectionString;
                admin = new MySqlConnection(ServerConnectionString);
                admin.Open();
            }

            public void CreateDatabase()
            {
                using (var command = admin.CreateCommand())
                {
                    command.CommandText = "CREATE DATABASE `" + Name + "`";
                    command.ExecuteNonQuery();
                    created = true;
                }
            }

            public void TrackDatabase() => created = true;

            public bool DatabaseExists()
            {
                using (var command = admin.CreateCommand())
                {
                    command.CommandText = "SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name = @name";
                    command.Parameters.AddWithValue("@name", Name);
                    return Convert.ToInt32(command.ExecuteScalar()) != 0;
                }
            }

            public void Dispose()
            {
                try
                {
                    if (!created) return;
                    using (var command = admin.CreateCommand())
                    {
                        command.CommandText = "DROP DATABASE IF EXISTS `" + Name + "`";
                        command.ExecuteNonQuery();
                    }
                }
                finally { admin.Dispose(); }
            }
        }
    }
}
