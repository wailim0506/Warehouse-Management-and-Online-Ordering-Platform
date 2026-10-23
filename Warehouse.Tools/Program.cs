using System;
using System.IO;
using System.Linq;
using LMCIS.controller.Development;

namespace Warehouse.Tools
{
    public static class DemoTool
    {
        public static int Run(string[] args, TextWriter output, TextWriter error, Func<string, string> getenv)
        {
            if (args == null) args = new string[0];
            if (output == null) output = TextWriter.Null;
            if (error == null) error = TextWriter.Null;
            if (getenv == null) getenv = Environment.GetEnvironmentVariable;

            if (args.Length == 1 && (args[0] == "--help" || args[0] == "help"))
            {
                WriteUsage(output);
                return 0;
            }

            if (args.Length == 1 && args[0] == "preview-demo")
                return Preview(output, error);

            if (args.Length >= 1 && args[0] == "seed-demo")
            {
                string databaseName;
                if (!TryReadDatabaseName(args, out databaseName))
                {
                    error.WriteLine("Invalid seed-demo arguments. Use --help for usage.");
                    return 2;
                }

                try
                {
                    DemoDatabaseSeeder.ValidateDatabaseName(databaseName);
                }
                catch (ArgumentException)
                {
                    error.WriteLine("Invalid demo database name. Use a name in the warehouse_demo namespace.");
                    return 2;
                }

                return Seed(databaseName, getenv, output, error);
            }

            error.WriteLine("Invalid arguments. Use --help for usage.");
            return 2;
        }

        private static bool TryReadDatabaseName(string[] args, out string databaseName)
        {
            databaseName = "warehouse_demo";
            if (args.Length == 1) return true;
            if (args.Length != 3 || args[1] != "--database" || string.IsNullOrWhiteSpace(args[2])) return false;
            databaseName = args[2];
            return true;
        }

        private static int Preview(TextWriter output, TextWriter error)
        {
            try
            {
                var data = DemoDataSet.LoadDefault();
                output.WriteLine("Synthetic demo data (version {0})", data.Version);
                output.WriteLine("Accounts:");
                foreach (var account in data.Accounts)
                    output.WriteLine("  {0}: {1} ({2})", account.UserId, account.Role, account.AccountId);
                output.WriteLine("Tables:");
                foreach (var table in data.Tables)
                    output.WriteLine("  {0}: {1} rows", table.Name, table.Rows.Count);
                return 0;
            }
            catch
            {
                error.WriteLine("Could not load the synthetic demo data.");
                return 1;
            }
        }

        private static int Seed(string databaseName, Func<string, string> getenv, TextWriter output, TextWriter error)
        {
            var serverConnectionString = getenv("WAREHOUSE_SEED_CONNECTION_STRING");
            var password = getenv("WAREHOUSE_DEMO_PASSWORD");
            if (string.IsNullOrWhiteSpace(serverConnectionString) || string.IsNullOrWhiteSpace(password))
            {
                error.WriteLine("Set WAREHOUSE_SEED_CONNECTION_STRING and WAREHOUSE_DEMO_PASSWORD to seed the demo database.");
                return 1;
            }

            try
            {
                var result = DemoDatabaseSeeder.Initialize(serverConnectionString, databaseName, password);
                if (!result.Created)
                    output.WriteLine("Database {0} was already initialized; existing records and passwords were preserved.", result.DatabaseName);
                else
                    output.WriteLine("Initialized demo database {0} (data version {1}).", result.DatabaseName, result.Version);

                foreach (var rowCount in result.RowCounts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    output.WriteLine("  {0}: {1} rows", rowCount.Key, rowCount.Value);
                return 0;
            }
            catch (ArgumentException exception) when (exception.ParamName == "serverConnectionString")
            {
                error.WriteLine("The seed server connection string is invalid.");
                return 1;
            }
            catch (ArgumentException exception) when (exception.ParamName == "databaseName")
            {
                error.WriteLine("Invalid demo database name. Use a name in the warehouse_demo namespace.");
                return 2;
            }
            catch (ArgumentException exception) when (exception.ParamName == "password")
            {
                error.WriteLine("The configured demo password is invalid.");
                return 1;
            }
            catch
            {
                error.WriteLine("Demo database initialization failed. Check the local database setup and permissions.");
                return 1;
            }
        }

        private static void WriteUsage(TextWriter output)
        {
            output.WriteLine("Warehouse synthetic demo data tools");
            output.WriteLine("  preview-demo");
            output.WriteLine("  seed-demo [--database NAME]   (default: warehouse_demo)");
            output.WriteLine("  --help");
            output.WriteLine("Seed configuration: WAREHOUSE_SEED_CONNECTION_STRING and WAREHOUSE_DEMO_PASSWORD.");
        }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            return DemoTool.Run(args, Console.Out, Console.Error, Environment.GetEnvironmentVariable);
        }
    }
}
