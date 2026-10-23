using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using LMCIS.controller.Utilities;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    public class AvatarStorageTests
    {
        [Fact]
        public void UploadCopiesSourceToConfiguredDirectoryAndPersistsGeneratedResource()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("portrait image.png", new byte[] { 1, 2, 3, 4 });
                var database = new StorageDatabase { ResourceId = 73 };
                var storage = new AvatarStorage(database, fixture.UploadDirectory);

                var id = storage.Upload(source, "LMS00001");

                Assert.Equal(73, id);
                Assert.True(File.Exists(source));
                var copies = Directory.GetFiles(fixture.UploadDirectory);
                var copied = Assert.Single(copies);
                Assert.Matches(@"^usr_LMS00001_[a-fA-F0-9]{32}_portrait image\.png$", Path.GetFileName(copied));
                Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(copied));
                Assert.Equal(1, database.TransactionCount);
                var insert = Assert.Single(database.Commands);
                Assert.Contains("INSERT INTO resource (name,type,path) VALUES (@name,@type,@path)", insert.Sql);
                Assert.Equal("portrait image.png", insert.Parameters["@name"]);
                Assert.Equal("avatar", insert.Parameters["@type"]);
                Assert.Equal(copied, insert.Parameters["@path"]);
                Assert.Single(database.ScalarQueries);
                Assert.Contains("SELECT LAST_INSERT_ID()", database.ScalarQueries[0].Sql);
            }
        }

        [Fact]
        public void UploadCanAssignInsertedResourceIdToCustomerWithBoundParameters()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("avatar.jpg", new byte[] { 9 });
                var database = new StorageDatabase { ResourceId = 27 };
                var id = new AvatarStorage(database, fixture.UploadDirectory).Upload(source, "LMC00003", true);

                Assert.Equal(27, id);
                var update = Assert.Single(database.Commands.Where(call => call.Sql.Contains("UPDATE customer")));
                Assert.Contains("SET imageID=@id WHERE customerID=@UID", update.Sql);
                Assert.Equal(27, update.Parameters["@id"]);
                Assert.Equal("LMC00003", update.Parameters["@UID"]);
            }
        }

        [Fact]
        public void UploadDatabaseFailureDeletesOnlyTheNewCopyAndKeepsSource()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("portrait.png", new byte[] { 5, 6 });
                var database = new StorageDatabase { Failure = new InvalidOperationException("database failure") };
                var storage = new AvatarStorage(database, fixture.UploadDirectory);

                Assert.Throws<InvalidOperationException>(() => storage.Upload(source, "LMS00001"));

                Assert.True(File.Exists(source));
                Assert.Empty(Directory.GetFiles(fixture.UploadDirectory));
            }
        }

        [Fact]
        public void AssignmentFailureDeletesCopiedFileAndKeepsSource()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("portrait.png", new byte[] { 5, 6 });
                var database = new StorageDatabase
                {
                    Failure = new InvalidOperationException("database failure"),
                    FailureOnSqlContains = "UPDATE customer"
                };
                var storage = new AvatarStorage(database, fixture.UploadDirectory);

                Assert.Throws<InvalidOperationException>(() => storage.Upload(source, "LMS00001", true));

                Assert.True(File.Exists(source));
                Assert.Empty(Directory.GetFiles(fixture.UploadDirectory));
                Assert.Equal(1, database.TransactionCount);
            }
        }

        [Fact]
        public void OwnerPersistenceFailureInsideUploadTransactionDeletesCopyAndKeepsSource()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("portrait.png", new byte[] { 5, 6 });
                var database = new StorageDatabase { ResourceId = 31 };
                var storage = new AvatarStorage(database, fixture.UploadDirectory);
                var persistenceFailure = new InvalidOperationException("customer persistence failed");
                var callbackRanInTransaction = false;

                var thrown = Assert.Throws<InvalidOperationException>(() => storage.UploadAndApply(
                    source, "LMC00001", id =>
                    {
                        callbackRanInTransaction = database.InTransaction;
                        Assert.Equal(31, id);
                        throw persistenceFailure;
                    }));

                Assert.Same(persistenceFailure, thrown);
                Assert.True(callbackRanInTransaction);
                Assert.True(File.Exists(source));
                Assert.Empty(Directory.GetFiles(fixture.UploadDirectory));
            }
        }

        [Fact]
        public void DeleteResolvesStoredPathToConfiguredRootAndRemovesTheFile()
        {
            using (var fixture = new StorageFixture())
            {
                var source = fixture.CreateSource("avatar.jpg", new byte[] { 7 });
                var database = new StorageDatabase { ResourceId = 9 };
                var storage = new AvatarStorage(database, fixture.UploadDirectory);
                storage.Upload(source, "LMS00001");
                var storedPath = (string)database.Commands.Single().Parameters["@path"];
                var resolvedPath = storage.GetPath(storedPath);

                Assert.Equal(storedPath, resolvedPath);
                Assert.True(File.Exists(resolvedPath));
                storage.Delete(storedPath);
                Assert.False(File.Exists(resolvedPath));
            }
        }

        [Fact]
        public void OwnerPathSeparatorsAreRejectedAndGetPathUsesOnlyTheBasename()
        {
            using (var fixture = new StorageFixture())
            {
                var storage = new AvatarStorage(new StorageDatabase(), fixture.UploadDirectory);

                Assert.Throws<ArgumentException>(() => storage.Upload(
                    fixture.CreateSource("avatar.png", new byte[] { 1 }), "../outside"));
                Assert.Equal(Path.Combine(fixture.UploadDirectory, "outside.png"),
                    storage.GetPath(Path.Combine("..", "outside.png")));
            }
        }

        private sealed class StorageFixture : IDisposable
        {
            private readonly string root = Path.Combine(Path.GetTempPath(), "avatar-storage-" + Guid.NewGuid().ToString("N"));
            public string UploadDirectory => Path.Combine(root, "uploads");

            public string CreateSource(string name, byte[] contents)
            {
                Directory.CreateDirectory(Path.Combine(root, "source"));
                var path = Path.Combine(root, "source", name);
                File.WriteAllBytes(path, contents);
                return path;
            }

            public void Dispose()
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private sealed class StorageDatabase : IDatabase
        {
            internal sealed class Call
            {
                public string Sql { get; set; }
                public Dictionary<string, object> Parameters { get; set; }
            }

            public readonly List<Call> Commands = new List<Call>();
            public readonly List<Call> ScalarQueries = new List<Call>();
            public int ResourceId { get; set; } = 1;
            public int TransactionCount { get; private set; }
            public bool InTransaction { get; private set; }
            public Exception Failure { get; set; }
            public string FailureOnSqlContains { get; set; }

            public void ExecuteInTransaction(Action action)
            {
                TransactionCount++;
                InTransaction = true;
                try { action(); }
                finally { InTransaction = false; }
            }

            public void ExecuteNonQueryCommand(string sqlQuery, Dictionary<string, object> queryParameters)
            {
                Commands.Add(Capture(sqlQuery, queryParameters));
                if (Failure != null && (FailureOnSqlContains == null || sqlQuery.Contains(FailureOnSqlContains)))
                    throw Failure;
            }

            public object ExecuteScalarCommand(string sqlQuery, Dictionary<string, object> queryParameters)
            {
                ScalarQueries.Add(Capture(sqlQuery, queryParameters));
                if (Failure != null) throw Failure;
                return ResourceId;
            }

            private static Call Capture(string sql, Dictionary<string, object> parameters) => new Call
            {
                Sql = sql,
                Parameters = parameters == null
                    ? new Dictionary<string, object>()
                    : new Dictionary<string, object>(parameters)
            };

            public void Dispose() { }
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
