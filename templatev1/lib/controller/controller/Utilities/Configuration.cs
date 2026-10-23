using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Configuration;
using System.IO;
using System.Linq;
using MySql.Data.MySqlClient;
using Microsoft.Extensions.Logging;

namespace LMCIS.controller.Utilities
{
    public class Configuration
    {
        public Configuration()
        {
            CreateAvatarFolder();
        }

        private static string GetApiKey() => GetGoogleMapsApiKey(ConfigurationManager.AppSettings,
            Environment.GetEnvironmentVariable);

        private static string GetConfiguredValue(NameValueCollection appSettings, Func<string, string> getEnvironment,
            string environmentName, string settingName)
        {
            var environmentValue = getEnvironment == null ? null : getEnvironment(environmentName);
            if (!string.IsNullOrWhiteSpace(environmentValue)) return environmentValue.Trim();

            var settingValue = appSettings[settingName];
            return string.IsNullOrWhiteSpace(settingValue) ? null : settingValue.Trim();
        }

        internal static List<string> GetDataBaseConnectionStringsList() =>
            GetDataBaseConnectionStringsList(ConfigurationManager.AppSettings, Environment.GetEnvironmentVariable);

        internal static List<string> GetDataBaseConnectionStringsList(NameValueCollection appSettings,
            Func<string, string> getEnvironment)
        {
            var environmentConnection = getEnvironment == null ? null : getEnvironment("WAREHOUSE_CONNECTION_STRING");
            if (!string.IsNullOrWhiteSpace(environmentConnection))
                return new List<string> { environmentConnection.Trim() };

            return appSettings.AllKeys
                .Where(key => key.StartsWith("ConnectionString"))
                .Select(key => appSettings[key])
                .Where(connectionString => !string.IsNullOrWhiteSpace(connectionString))
                .Select(connectionString => connectionString.Trim())
                .ToList();
        }

        internal static string GetGoogleMapsApiKey(NameValueCollection appSettings,
            Func<string, string> getEnvironment)
        {
            var apiKey = GetConfiguredValue(appSettings, getEnvironment,
                "WAREHOUSE_GOOGLE_MAPS_API_KEY", "GoogleMapsApiKey");
            if (string.IsNullOrWhiteSpace(apiKey) || IsPlaceholderApiKey(apiKey))
                throw new InvalidOperationException(
                    "Google Maps API key is not configured. Set WAREHOUSE_GOOGLE_MAPS_API_KEY or GoogleMapsApiKey.");

            return apiKey;
        }

        private static bool IsPlaceholderApiKey(string apiKey) =>
            string.Equals(apiKey, "Your_API_key", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(apiKey, "YOUR_API_KEY", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(apiKey, "YOUR_API_KEY_HERE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(apiKey, "replace_me", StringComparison.OrdinalIgnoreCase);

        public static string DataBaseConnectionString
        {
            get
            {
                var connectionStrings = GetDataBaseConnectionStringsList();
                if (connectionStrings.Count == 0)
                    throw new InvalidOperationException(
                        "Database connection is not configured. Set WAREHOUSE_CONNECTION_STRING or add a ConnectionString setting.");
                return TestConnection(connectionStrings);
            }
        }

        public static string TestConnection(List<string> connectionStrings)
        {
            return connectionStrings.FirstOrDefault(connectionString =>
            {
                try
                {
                    using (var connection =
                           new MySqlConnection(new MySqlConnectionStringBuilder(connectionString).ConnectionString))
                    {
                        connection.Open();
                        return true;
                    }
                }
                catch
                {
                    return false;
                }
            }) ?? throw new Exception("No valid connection string found.");
        }

        public static string GoogleMapsApiKey => GetApiKey();

        public static string UploadDirectory => GetUploadDirectory(ConfigurationManager.AppSettings,
            Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory());

        internal static string GetUploadDirectory(NameValueCollection appSettings, Func<string, string> getEnvironment,
            string currentDirectory)
        {
            var configuredPath = GetConfiguredValue(appSettings, getEnvironment,
                "WAREHOUSE_UPLOAD_DIRECTORY", "UploadDirectory");
            if (string.IsNullOrWhiteSpace(configuredPath)) configuredPath = "Upload";
            return Path.GetFullPath(Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(currentDirectory, configuredPath));
        }

        public static bool IsDevMode() => GetDevMode(ConfigurationManager.AppSettings,
            Environment.GetEnvironmentVariable);

        public static bool ShowConsole => GetShowConsole(ConfigurationManager.AppSettings,
            Environment.GetEnvironmentVariable);

        public static LogLevel LogMinimumLevel => GetLogMinimumLevel(ConfigurationManager.AppSettings,
            Environment.GetEnvironmentVariable);

        internal static bool GetShowConsole(NameValueCollection appSettings, Func<string, string> getEnvironment)
        {
            string value = getEnvironment == null ? null : getEnvironment("WAREHOUSE_SHOW_CONSOLE");
            if (value == null) value = appSettings["ShowConsole"];
            return bool.TryParse(value, out var enabled) && enabled;
        }

        internal static LogLevel GetLogMinimumLevel(NameValueCollection appSettings,
            Func<string, string> getEnvironment)
        {
            string value = getEnvironment == null ? null : getEnvironment("WAREHOUSE_LOG_LEVEL");
            if (value == null) value = appSettings["LogMinimumLevel"];
            return Enum.TryParse(value, true, out LogLevel level) && Enum.IsDefined(typeof(LogLevel), level)
                ? level : LogLevel.Information;
        }

        internal static bool GetDevMode(NameValueCollection appSettings, Func<string, string> getEnvironment)
        {
            var configuredValue = getEnvironment == null ? null : getEnvironment("WAREHOUSE_DEV_MODE");
            if (configuredValue == null) configuredValue = appSettings["DevMode"];
            return bool.TryParse(configuredValue, out var isDevMode) && isDevMode;
        }

        public static void CreateAvatarFolder()
        {
            if (!Directory.Exists(UploadDirectory)) Directory.CreateDirectory(UploadDirectory);
        }
    }
}
