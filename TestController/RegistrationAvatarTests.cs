using System;
using System.Dynamic;
using System.IO;
using LMCIS.controller;
using LMCIS.controller.Utilities;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    [Trait("Category", "DatabaseIntegration")]
    public class RegistrationAvatarTests
    {
        [DatabaseFact]
        public void RegistrationWithAvatarCommitsCustomerAccountAddressAndResource()
        {
            using (var fixture = new RegistrationDatabase())
            using (var files = new AvatarFiles())
            {
                var controller = fixture.CreateRecovery(files.UploadDirectory);

                Assert.True(controller.create(NewUser(), files.SourcePath));

                using (var observer = new Database(fixture.ConnectionString))
                {
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer"));
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer_account"));
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer_dfadd"));
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM resource"));

                    var imageId = Convert.ToInt32(observer.ExecuteScalarCommand(
                        "SELECT imageID FROM customer WHERE customerID = 'LMC00001'", null));
                    Assert.True(imageId > 0);
                    Assert.Equal(imageId, IntValue(observer,
                        "SELECT id FROM resource WHERE type = 'avatar'"));
                    Assert.Equal("CA00001", observer.ExecuteScalarCommand(
                        "SELECT customerAccountID FROM customer_account WHERE customerID = 'LMC00001'", null));
                    Assert.Equal(1, IntValue(observer,
                        "SELECT dfadd FROM customer_dfadd WHERE customerID = 'LMC00001'"));
                }

                Assert.True(File.Exists(files.SourcePath));
                var copiedFile = Assert.Single(Directory.GetFiles(files.UploadDirectory));
                Assert.Equal(File.ReadAllBytes(files.SourcePath), File.ReadAllBytes(copiedFile));
            }
        }

        [DatabaseFact]
        public void AccountInsertFailureRollsBackRegistrationAndRemovesOnlyUploadedCopy()
        {
            using (var fixture = new RegistrationDatabase())
            using (var files = new AvatarFiles())
            {
                fixture.Execute("CREATE TRIGGER reject_registration_account BEFORE INSERT ON customer_account " +
                    "FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Injected account insert failure'");
                var controller = fixture.CreateRecovery(files.UploadDirectory);

                Assert.False(controller.create(NewUser(), files.SourcePath));

                using (var observer = new Database(fixture.ConnectionString))
                {
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer_account"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer_dfadd"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM resource"));
                }

                Assert.True(File.Exists(files.SourcePath));
                Assert.Empty(Directory.GetFiles(files.UploadDirectory));
            }
        }

        [DatabaseFact]
        public void RegistrationWithoutAvatarCommitsWithoutCreatingAResource()
        {
            using (var fixture = new RegistrationDatabase())
            {
                Assert.True(fixture.CreateRecovery(null).create(NewUser()));

                using (var observer = new Database(fixture.ConnectionString))
                {
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer"));
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer_account"));
                    Assert.Equal(1, IntValue(observer, "SELECT COUNT(*) FROM customer_dfadd"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM resource"));
                    Assert.Equal(DBNull.Value, observer.ExecuteScalarCommand("SELECT imageID FROM customer", null));
                }
            }
        }

        [DatabaseFact]
        public void DefaultAddressFailureRollsBackRegistrationWithoutAvatar()
        {
            using (var fixture = new RegistrationDatabase())
            {
                fixture.Execute("CREATE TRIGGER reject_registration_address BEFORE INSERT ON customer_dfadd " +
                    "FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Injected address insert failure'");

                Assert.False(fixture.CreateRecovery(null).create(NewUser()));

                using (var observer = new Database(fixture.ConnectionString))
                {
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer_account"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM customer_dfadd"));
                    Assert.Equal(0, IntValue(observer, "SELECT COUNT(*) FROM resource"));
                }
            }
        }

        private static dynamic NewUser()
        {
            dynamic user = new ExpandoObject();
            user.pwd = "ValidPassword123!";
            user.fName = "Test";
            user.lName = "Customer";
            user.gender = "F";
            user.email = "test.customer@example.com";
            user.company = "Test Company";
            user.phone = "12345678901";
            user.province = "Ontario";
            user.city = "Hamilton";
            user.address1 = "1 Main Street";
            user.address2 = "2 Side Street";
            user.joinDate = new DateTime(2026, 1, 2);
            user.payment = "Visa";
            user.IMG = null;
            user.dateOfBirth = new DateTime(1990, 3, 4);
            return user;
        }

        private static int IntValue(Database db, string sql)
        {
            return Convert.ToInt32(db.ExecuteScalarCommand(sql, null));
        }

        private sealed class AvatarFiles : IDisposable
        {
            private readonly string root = Path.Combine(Path.GetTempPath(), "warehouse_registration_avatar_" +
                Guid.NewGuid().ToString("N"));

            public string SourcePath { get; private set; }
            public string UploadDirectory { get; private set; }

            public AvatarFiles()
            {
                Directory.CreateDirectory(root);
                SourcePath = Path.Combine(root, "portrait.png");
                UploadDirectory = Path.Combine(root, "uploads");
                Directory.CreateDirectory(UploadDirectory);
                File.WriteAllBytes(SourcePath, new byte[] { 7, 11, 23, 42 });
            }

            public void Dispose()
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        // Every test uses a private schema. The configured database is used only as an admin connection.
        private sealed class RegistrationDatabase : IDisposable
        {
            private readonly string name = "warehouse_registration_" + Guid.NewGuid().ToString("N");
            private readonly MySqlConnection admin;
            private bool schemaCreated;

            public string ConnectionString { get; private set; }
            public Database Database { get; private set; }

            public RegistrationDatabase()
            {
                var options = new MySqlConnectionStringBuilder(
                    Environment.GetEnvironmentVariable("WAREHOUSE_TEST_CONNECTION_STRING"))
                {
                    Database = string.Empty,
                    ConnectionTimeout = 5,
                    DefaultCommandTimeout = 10,
                    Pooling = false
                };
                admin = new MySqlConnection(options.ConnectionString);
                admin.Open();
                try
                {
                    using (var command = admin.CreateCommand())
                    {
                        command.CommandText = "CREATE DATABASE `" + name + "`";
                        command.ExecuteNonQuery();
                        schemaCreated = true;
                    }

                    options.Database = name;
                    ConnectionString = options.ConnectionString;
                    Database = new Database(ConnectionString);
                    Execute(
                        "CREATE TABLE resource (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, name VARCHAR(255), type VARCHAR(255), path VARCHAR(255)) ENGINE=InnoDB; " +
                        "CREATE TABLE customer (customerID CHAR(8) NOT NULL, firstName VARCHAR(20) NOT NULL, lastName VARCHAR(20) NOT NULL, sex CHAR(1) NOT NULL, emailAddress VARCHAR(30) NOT NULL, company CHAR(30) NOT NULL, phoneNumber CHAR(11) NOT NULL, province VARCHAR(10) NOT NULL, city VARCHAR(10) NOT NULL, companyAddress VARCHAR(50) NOT NULL, warehouseAddress VARCHAR(50) NOT NULL, joinDate DATE NOT NULL, paymentMethod VARCHAR(10) NOT NULL, imageID CHAR(8) NULL, dateOfBirth DATE NULL, warehouseAddress2 VARCHAR(50) NULL, PRIMARY KEY (customerID)) ENGINE=InnoDB; " +
                        "CREATE TABLE customer_account (customerAccountID CHAR(8) NOT NULL, customerID CHAR(8) NOT NULL, isLM CHAR(1) NOT NULL, Status VARCHAR(10) NOT NULL, Password VARCHAR(100) NOT NULL, createDate DATE NOT NULL, pwdChangeDate DATE NOT NULL, PRIMARY KEY (customerAccountID)) ENGINE=InnoDB; " +
                        "CREATE TABLE customer_dfadd (customerID CHAR(8) NOT NULL, dfadd INT NOT NULL, PRIMARY KEY (customerID)) ENGINE=InnoDB");
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public RecoveryController CreateRecovery(string uploadDirectory)
            {
                return new RecoveryController(null, Database, uploadDirectory == null
                    ? null : new AvatarStorage(Database, uploadDirectory));
            }

            public void Execute(string sql) => Database.ExecuteNonQueryCommand(sql, null);

            public void Dispose()
            {
                Database?.Dispose();
                try
                {
                    if (schemaCreated)
                    {
                        using (var command = admin.CreateCommand())
                        {
                            command.CommandText = "DROP DATABASE IF EXISTS `" + name + "`";
                            command.ExecuteNonQuery();
                        }
                        schemaCreated = false;
                    }
                }
                finally { admin.Dispose(); }
            }
        }
    }
}
