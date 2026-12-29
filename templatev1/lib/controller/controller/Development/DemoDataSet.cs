using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace LMCIS.controller.Development
{
    public sealed class DemoAccount
    {
        public string Role { get; internal set; }
        public string UserId { get; internal set; }
        public string AccountId { get; internal set; }
    }

    public sealed class DemoTable
    {
        public string Name { get; internal set; }
        public IReadOnlyList<IReadOnlyDictionary<string, object>> Rows { get; internal set; }
    }

    public sealed class DemoDataSet
    {
        private const string DataResourceName = "LMCIS.controller.Demo.data.json";
        private const string SchemaResourceName = "LMCIS.controller.Demo.schema.sql";
        private readonly Dictionary<string, DemoTable> tablesByName;

        private DemoDataSet(int version, IReadOnlyList<DemoAccount> accounts,
            IReadOnlyList<DemoTable> tables, string schemaSql)
        {
            Version = version;
            Accounts = accounts;
            Tables = tables;
            SchemaSql = schemaSql;
            tablesByName = tables.ToDictionary(table => table.Name, StringComparer.OrdinalIgnoreCase);
        }

        public int Version { get; private set; }
        public IReadOnlyList<DemoAccount> Accounts { get; private set; }
        public IReadOnlyList<DemoTable> Tables { get; private set; }
        public string SchemaSql { get; private set; }

        internal static string DiscountMigrationSql => ReadResource(
            typeof(DemoDataSet).GetTypeInfo().Assembly, "LMCIS.controller.Demo.order-discount.sql");

        public static DemoDataSet LoadDefault(DateTime? referenceDate = null)
        {
            var assembly = typeof(DemoDataSet).GetTypeInfo().Assembly;
            var json = ReadResource(assembly, DataResourceName);
            var schema = ReadResource(assembly, SchemaResourceName);
            return Parse(json, schema, referenceDate ?? DateTime.Today);
        }

        public static DemoDataSet Load(string json, DateTime? referenceDate = null)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            return Parse(json, ReadResource(typeof(DemoDataSet).GetTypeInfo().Assembly, SchemaResourceName),
                referenceDate ?? DateTime.Today);
        }

        public DataTable GetTable(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A table name is required.", nameof(name));
            DemoTable table;
            if (!tablesByName.TryGetValue(name, out table))
                throw new KeyNotFoundException("The demo fixture does not contain table '" + name + "'.");

            var result = new DataTable(table.Name);
            var columns = table.Rows.Count == 0
                ? Enumerable.Empty<string>()
                : table.Rows.SelectMany(row => row.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns) result.Columns.Add(column, typeof(object));
            foreach (var sourceRow in table.Rows)
            {
                var row = result.NewRow();
                foreach (var value in sourceRow) row[value.Key] = value.Value ?? DBNull.Value;
                result.Rows.Add(row);
            }
            return result;
        }

        private static DemoDataSet Parse(string json, string schema, DateTime referenceDate)
        {
            using (var document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw new FormatException("Demo fixture root must be an object.");
                JsonElement versionElement, accountsElement, tablesElement;
                if (!root.TryGetProperty("version", out versionElement) || !versionElement.TryGetInt32(out var version) || version < 1)
                    throw new FormatException("Demo fixture version must be a positive integer.");
                if (!root.TryGetProperty("accounts", out accountsElement) || accountsElement.ValueKind != JsonValueKind.Array)
                    throw new FormatException("Demo fixture accounts must be an array.");
                if (!root.TryGetProperty("tables", out tablesElement) || tablesElement.ValueKind != JsonValueKind.Object)
                    throw new FormatException("Demo fixture tables must be an object.");

                var accounts = new List<DemoAccount>();
                foreach (var account in accountsElement.EnumerateArray())
                {
                    if (account.ValueKind != JsonValueKind.Object) throw new FormatException("Each demo account must be an object.");
                    accounts.Add(new DemoAccount
                    {
                        Role = RequiredString(account, "role"),
                        UserId = RequiredString(account, "userId"),
                        AccountId = RequiredString(account, "accountId")
                    });
                }

                var tables = new List<DemoTable>();
                foreach (var property in tablesElement.EnumerateObject())
                {
                    if (property.Value.ValueKind != JsonValueKind.Array)
                        throw new FormatException("Rows for table '" + property.Name + "' must be an array.");
                    var rows = new List<IReadOnlyDictionary<string, object>>();
                    foreach (var row in property.Value.EnumerateArray())
                    {
                        if (row.ValueKind != JsonValueKind.Object) throw new FormatException("Each fixture row must be an object.");
                        var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                        foreach (var field in row.EnumerateObject())
                            values.Add(field.Name, ConvertValue(field.Value, field.Name, referenceDate.Date));
                        rows.Add(new ReadOnlyDictionary<string, object>(values));
                    }
                    tables.Add(new DemoTable
                    {
                        Name = property.Name,
                        Rows = new ReadOnlyCollection<IReadOnlyDictionary<string, object>>(rows)
                    });
                }

                return new DemoDataSet(version,
                    new ReadOnlyCollection<DemoAccount>(accounts),
                    new ReadOnlyCollection<DemoTable>(tables), schema);
            }
        }

        private static object ConvertValue(JsonElement value, string fieldName, DateTime referenceDate)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Null:
                    return DBNull.Value;
                case JsonValueKind.String:
                    var text = value.GetString();
                    if (text == "$today") return referenceDate;
                    if (text == "$today-3") return referenceDate.AddDays(-3);
                    if (text == "$feedbackId") return "FB" + referenceDate.ToString("yy", CultureInfo.InvariantCulture) + "001";
                    if (text == "$passwordHash" && fieldName.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
                        return text;
                    if (text.StartsWith("$", StringComparison.Ordinal))
                        throw new FormatException("Unknown or misplaced fixture token in field '" + fieldName + "'.");
                    return text;
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                case JsonValueKind.Number:
                    long integer;
                    return value.TryGetInt64(out integer) ? (object)integer : value.GetDouble();
                default:
                    throw new FormatException("Fixture cells must contain scalar values in field '" + fieldName + "'.");
            }
        }

        private static string RequiredString(JsonElement element, string propertyName)
        {
            JsonElement value;
            if (!element.TryGetProperty(propertyName, out value) || value.ValueKind != JsonValueKind.String)
                throw new FormatException("Demo account field '" + propertyName + "' must be a string.");
            return value.GetString();
        }

        private static string ReadResource(Assembly assembly, string name)
        {
            using (var stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null) throw new InvalidOperationException("Embedded demo resource is missing: " + name);
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }
}
