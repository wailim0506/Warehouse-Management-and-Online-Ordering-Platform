using System;
using System.Collections.Generic;
using LMCIS.controller.Utilities;

namespace LMCIS.controller
{
    public class DevTools : abstractController, IDisposable
    {
        private const string StaffAccountTable = "staff_account";
        private const string CustomerAccountTable = "customer_account";
        private const string StaffIdField = "staffID";
        private const string CustomerIdField = "customerID";
        private readonly Func<bool> _isDevMode;
        private bool _ownsDatabase;

        public DevTools() : this(null, () => Configuration.IsDevMode())
        {
        }

        public DevTools(IDatabase database, Func<bool> isDevMode)
        {
            _db = database;
            _isDevMode = isDevMode ?? throw new ArgumentNullException(nameof(isDevMode));
        }

        public static string HashPassword(string password)
        {
            return RecoveryController.HashPassword(password);
        }

        public bool DeveloperToolForgetPassword(string userId, string newPassword)
        {
            if (!_isDevMode()) return false;
            if (!IsSupportedUserId(userId) || string.IsNullOrWhiteSpace(newPassword)) return false;

            string passwordHash = HashPassword(newPassword);
            string updateQuery = ResolveUpdatePasswordQuery(userId);
            var parameters = new Dictionary<string, object>
            {
                { "@password", passwordHash },
                { "@userID", userId.Trim() }
            };

            IDatabase database = GetDatabase();
            database.ExecuteNonQueryCommand(updateQuery, parameters);
            object affectedRows = database.ExecuteScalarCommand("SELECT ROW_COUNT()", null);
            return affectedRows != null && Convert.ToInt32(affectedRows) > 0;
        }

        private IDatabase GetDatabase()
        {
            if (_db == null)
            {
                _db = new Database();
                _ownsDatabase = true;
            }
            return _db;
        }

        private static bool IsSupportedUserId(string userId)
        {
            return !string.IsNullOrWhiteSpace(userId) &&
                   (userId.Trim().StartsWith("LMS", StringComparison.Ordinal) ||
                    userId.Trim().StartsWith("LMC", StringComparison.Ordinal));
        }

        private static string ResolveUpdatePasswordQuery(string userId)
        {
            return userId.Trim().StartsWith("LMS", StringComparison.Ordinal)
                ? $"UPDATE {StaffAccountTable} SET password = @password WHERE {StaffIdField} = @userID"
                : $"UPDATE {CustomerAccountTable} SET password = @password WHERE {CustomerIdField} = @userID";
        }

        public void Dispose()
        {
            if (_ownsDatabase) _db?.Dispose();
            _db = null;
            _ownsDatabase = false;
        }
    }
}
