using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LMCIS.controller.Utilities
{
    public class AvatarStorage
    {
        private readonly IDatabase _db;
        private readonly string _directory;

        public AvatarStorage(IDatabase db)
            : this(db, Configuration.UploadDirectory)
        {
        }

        internal AvatarStorage(IDatabase db, string directory)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Upload directory is required.", nameof(directory));
            _directory = Path.GetFullPath(directory);
        }

        public int Upload(string sourcePath, string ownerId, bool assignToCustomer = false)
        {
            return UploadAndApply(sourcePath, ownerId, assignToCustomer
                ? (Action<int>)(resourceId =>
                {
                    _db.ExecuteNonQueryCommand(
                        "UPDATE customer SET imageID=@id WHERE customerID=@UID",
                        new Dictionary<string, object>
                        {
                            { "@id", resourceId },
                            { "@UID", ownerId }
                        });
                })
                : null);
        }

        internal int UploadAndApply(string sourcePath, string ownerId, Action<int> persistOwner)
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("Source path is required.", nameof(sourcePath));
            if (string.IsNullOrWhiteSpace(ownerId) || ownerId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                ownerId.IndexOf('/') >= 0 || ownerId.IndexOf('\\') >= 0)
                throw new ArgumentException("Owner ID must not contain path characters.", nameof(ownerId));
            if (!File.Exists(sourcePath)) throw new FileNotFoundException("Avatar source file does not exist.", sourcePath);

            var originalName = Path.GetFileName(sourcePath);
            if (string.IsNullOrWhiteSpace(originalName)) throw new ArgumentException("Source file name is invalid.", nameof(sourcePath));

            Directory.CreateDirectory(_directory);
            var storedName = "usr_" + ownerId + "_" + Guid.NewGuid().ToString("N") + "_" + originalName;
            var storedPath = Path.Combine(_directory, storedName);
            var copied = false;
            try
            {
                File.Copy(sourcePath, storedPath);
                copied = true;

                var resourceId = 0;
                _db.ExecuteInTransaction(() =>
                {
                    _db.ExecuteNonQueryCommand(
                        "INSERT INTO resource (name,type,path) VALUES (@name,@type,@path)",
                        new Dictionary<string, object>
                        {
                            { "@name", originalName },
                            { "@type", "avatar" },
                            { "@path", storedPath }
                        });
                    var insertedId = _db.ExecuteScalarCommand("SELECT LAST_INSERT_ID()", null);
                    resourceId = Convert.ToInt32(insertedId, CultureInfo.InvariantCulture);
                    persistOwner?.Invoke(resourceId);
                });
                return resourceId;
            }
            catch
            {
                if (copied)
                {
                    try { File.Delete(storedPath); }
                    catch { /* Preserve the database or copy failure. */ }
                }
                throw;
            }
        }

        public string GetPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("File path is required.", nameof(filePath));
            var normalizedPath = filePath.Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
            var basename = Path.GetFileName(normalizedPath);
            if (string.IsNullOrWhiteSpace(basename) || basename == "." || basename == "..")
                throw new ArgumentException("File path must include a file name.", nameof(filePath));
            return Path.Combine(_directory, basename);
        }

        public void Delete(string filePath)
        {
            File.Delete(GetPath(filePath));
        }
    }
}
