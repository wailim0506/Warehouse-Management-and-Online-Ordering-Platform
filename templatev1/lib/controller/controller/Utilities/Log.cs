using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LMCIS.controller.Utilities
{
    public class Log
    {
        private static readonly object Sync = new object();
        private const int RecentEntryCapacity = 1000;
        private const int MaximumEntryCharacters = 8192;
        private static readonly Queue<string> RecentEntries = new Queue<string>(RecentEntryCapacity);
        private static volatile ILogger<Log> logger = NullLogger<Log>.Instance;
        private static int minimumLevel = (int)LogLevel.Information;
        private static bool preInitializationEntriesReplayed;
        [ThreadStatic] private static bool writingCapturedTrace;
        private static readonly DynamicConsoleLoggerProvider ConsoleProvider = new DynamicConsoleLoggerProvider();
        private static readonly Lazy<ILoggerFactory> ConsoleLoggerFactory = new Lazy<ILoggerFactory>(() =>
            LoggerFactory.Create(builder => builder.AddFilter((category, level) => level >= MinimumLevel && level != LogLevel.None)
                .AddProvider(ConsoleProvider)));
        private static readonly string CurrentTime = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
        private static readonly string LogDirectory = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
        private static readonly string LogFileName = Path.Combine(LogDirectory, $"Log-{CurrentTime}.txt");

        public static string CurrentLogFilePath { get { return LogFileName; } }
        public static LogLevel MinimumLevel
        {
            get { return (LogLevel)System.Threading.Volatile.Read(ref minimumLevel); }
            set { System.Threading.Volatile.Write(ref minimumLevel, (int)value); }
        }

        public static string[] ReadRecentEntries(int maxEntries = 100)
        {
            if (maxEntries <= 0) return new string[0];
            lock (Sync) return RecentEntries.Reverse().Take(Math.Min(maxEntries, RecentEntryCapacity)).Reverse().ToArray();
        }

        internal static void FlushPendingConsoleEntries() { ConsoleProvider.FlushPending(); }

        static Log()
        {
            try
            {
                Trace.Listeners.Add(new DiagnosticTraceListener());
            }
            catch (Exception) { }
        }

        public Log(ILogger<Log> logger = null)
        {
            lock (Sync)
            {
                try { Log.logger = logger ?? ConsoleLoggerFactory.Value.CreateLogger<Log>(); }
                catch (Exception) { Log.logger = NullLogger<Log>.Instance; }
                try
                {
                    if (logger == null && !preInitializationEntriesReplayed)
                    {
                        preInitializationEntriesReplayed = true;
                        foreach (var entry in RecentEntries)
                            Log.logger.Log(LogLevel.Information, "{LogMessage}", entry);
                    }
                }
                catch (Exception) { }
                StoreAndWrite(null);
            }
        }

        public static void LogMessage(LogLevel logLevel, string programName, string message)
        {
            Write(logLevel, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] - [{logLevel}] - [{programName}] - {message}");
        }

        public static void LogException(Exception ex, string programName)
        {
            Write(LogLevel.Error, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] - [Exception] - [{programName}] - {FormatException(ex)}");
        }

        private static string FormatException(Exception exception)
        {
            if (exception == null) return "Unknown exception";
            var builder = new StringBuilder();
            var seen = new HashSet<Exception>();
            var current = exception;
            for (var depth = 0; current != null && depth < 8 && seen.Add(current); depth++)
            {
                if (depth > 0) builder.Append(" | Inner: ");
                builder.Append(current.GetType().FullName ?? current.GetType().Name);
                builder.Append(" HRESULT=0x").Append(current.HResult.ToString("X8"));
                var stack = current.StackTrace;
                if (!string.IsNullOrWhiteSpace(stack)) builder.Append(" Stack=").Append(stack.Length > 1200 ? stack.Substring(0, 1200) : stack);
                current = current.InnerException;
            }
            if (current != null) builder.Append(" | Inner: <truncated or cyclic>");
            var text = builder.ToString();
            return text.Length > 4000 ? text.Substring(0, 4000) : text;
        }

        private static void Write(LogLevel level, string message)
        {
            if (level < MinimumLevel || level == LogLevel.None) return;
            if (message != null && message.Length > MaximumEntryCharacters)
                message = message.Substring(0, MaximumEntryCharacters) + " <truncated>";
            try { logger.Log(level, "{LogMessage}", message); }
            catch (Exception) { }
            StoreAndWrite(message);
        }

        private static void StoreAndWrite(string message)
        {
            lock (Sync)
            {
                if (message != null)
                {
                    if (RecentEntries.Count == RecentEntryCapacity) RecentEntries.Dequeue();
                    RecentEntries.Enqueue(message);
                }
                try
                {
                    Directory.CreateDirectory(LogDirectory);
                    File.AppendAllText(LogFileName, message == null ? string.Empty : message + Environment.NewLine);
                }
                catch (Exception) { }
            }
        }

        private sealed class DiagnosticTraceListener : TraceListener
        {
            public override void Write(string message) { Capture(message); }
            public override void WriteLine(string message) { Capture(message); }
            private static void Capture(string message)
            {
                if (writingCapturedTrace || string.IsNullOrEmpty(message)) return;
                writingCapturedTrace = true;
                try { Log.Write(LogLevel.Debug, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] - [Trace] - {message}"); }
                finally { writingCapturedTrace = false; }
            }
        }

        private sealed class DynamicConsoleLoggerProvider : ILoggerProvider
        {
            private const int PendingCapacity = 1000;
            private readonly object sync = new object();
            private readonly Queue<string> pending = new Queue<string>(PendingCapacity);
            private readonly TextWriter initialWriter = Console.Out;

            public ILogger CreateLogger(string categoryName) { return new DynamicConsoleLogger(this); }
            public void Dispose() { }

            private void Write(LogLevel level, EventId eventId, string message)
            {
                lock (sync)
                {
                    try
                    {
                        if (!DiagnosticsConsole.Shared.IsVisible && ReferenceEquals(Console.Out, initialWriter))
                        {
                            if (pending.Count == PendingCapacity) pending.Dequeue();
                            pending.Enqueue(message);
                            return;
                        }
                        WritePendingAndCurrent(message);
                    }
                    catch (Exception)
                    {
                        if (pending.Count == PendingCapacity) pending.Dequeue();
                        pending.Enqueue(message);
                    }
                }
            }

            public void FlushPending()
            {
                lock (sync)
                {
                    try { WritePendingAndCurrent(null); }
                    catch (Exception) { }
                }
            }

            private void WritePendingAndCurrent(string current)
            {
                var writer = Console.Out;
                while (pending.Count > 0)
                {
                    writer.WriteLine(pending.Peek());
                    pending.Dequeue();
                }
                if (current != null) writer.WriteLine(current);
            }

            private sealed class DynamicConsoleLogger : ILogger
            {
                private readonly DynamicConsoleLoggerProvider provider;
                public DynamicConsoleLogger(DynamicConsoleLoggerProvider provider) { this.provider = provider; }
                public IDisposable BeginScope<TState>(TState state) { return null; }
                public bool IsEnabled(LogLevel logLevel) { return logLevel != LogLevel.None && logLevel >= MinimumLevel; }
                public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
                    Func<TState, Exception, string> formatter)
                {
                    if (IsEnabled(logLevel) && formatter != null) provider.Write(logLevel, eventId, formatter(state, exception));
                }
            }
        }
    }
}
