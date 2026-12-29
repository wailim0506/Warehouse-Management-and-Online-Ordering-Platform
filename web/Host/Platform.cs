namespace LMCIS.controller.Utilities;

// The web host has no WinForms app.config or desktop log destination.
internal static class Configuration
{
    internal static string[] GetDataBaseConnectionStringsList() =>
        [Environment.GetEnvironmentVariable("WAREHOUSE_CONNECTION_STRING") ?? throw new InvalidOperationException("Missing database configuration.")];
}

internal sealed class Log
{
    public static void LogMessage(LogLevel level, string source, string message)
    {
        if (level >= LogLevel.Warning) Console.Error.WriteLine("{0} in {1}", level, source);
    }

    public static void LogException(Exception error, string source) =>
        Console.Error.WriteLine("{0} in {1} {2}", error.GetType().Name, source, (error.GetBaseException() as MySql.Data.MySqlClient.MySqlException)?.Number);
}
