using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace TestController
{
    [CollectionDefinition("Logging", DisableParallelization = true)]
    public class LoggingCollection { }

    [Collection("Logging")]
    public class LoggingTests
    {
        [Fact]
        public void LoggingBeforeExplicitInitializationDoesNotFail()
        {
            WithIsolatedLog((probe, directory) =>
                Assert.Null(Record.Exception(() => probe.Write())));
        }

        [Fact]
        public void DefaultConsoleLoggerCanBeInitializedWithItsRuntimeDependencies()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.InitializeConsole();
                probe.Write();
                Assert.Contains("diagnostic", File.ReadAllText(
                    Directory.GetFiles(Path.Combine(directory, "Logs")).Single()));
            });
        }

        [Fact]
        public void DefaultLoggerUsesConsoleWriterInstalledAfterInitialization()
        {
            WithIsolatedLog((probe, directory) => Assert.True(probe.ConsoleWriterReceivesLaterLogs()));
        }

        [Fact]
        public void AnUnavailableLogFileDoesNotInterruptTheCaller()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                var logFile = Directory.GetFiles(Path.Combine(directory, "Logs")).Single();
                using (var unavailable = new FileStream(logFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.Null(Record.Exception(() => probe.Write()));
            });
        }

        [Fact]
        public void ConcurrentDiagnosticsAreWrittenWithoutLostMessages()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                probe.WriteConcurrently();
                var logFile = Directory.GetFiles(Path.Combine(directory, "Logs")).Single();
                Assert.Equal(30, File.ReadAllLines(logFile).Count(line => line.Contains("parallel diagnostic")));
            });
        }

        [Fact]
        public void ExceptionDiagnosticsDoNotIncludeSensitiveExceptionMessages()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                probe.WriteException();
                var logFile = Directory.GetFiles(Path.Combine(directory, "Logs")).Single();
                var content = File.ReadAllText(logFile);
                Assert.Contains("InvalidOperationException", content);
                Assert.DoesNotContain("private-password-value", content);
            });
        }

        [Fact]
        public void ExceptionDiagnosticsIncludeSafeTechnicalDetails()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                probe.WriteDetailedException();
                var content = File.ReadAllText(Directory.GetFiles(Path.Combine(directory, "Logs")).Single());
                Assert.Contains("HRESULT", content);
                Assert.Contains("at ", content);
                Assert.Contains("ArgumentException", content);
                Assert.DoesNotContain("private-password-value", content);
            });
        }

        [Fact]
        public void RecentEntriesAreBoundedAndMinimumLevelCanBeChanged()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                probe.SetMinimumLevel(LogLevel.Warning);
                probe.WriteAt(LogLevel.Information, "filtered diagnostic");
                probe.WriteAt(LogLevel.Warning, "retained diagnostic");
                Assert.DoesNotContain(probe.ReadRecentEntries(20), line => line.Contains("filtered diagnostic"));
                Assert.Contains(probe.ReadRecentEntries(1), line => line.Contains("retained diagnostic"));
                Assert.EndsWith(Path.GetFileName(Directory.GetFiles(Path.Combine(directory, "Logs")).Single()),
                    probe.GetLogFilePath());
            });
        }

        [Fact]
        public void TraceOutputIsCapturedAndDebugOutputIsCapturedInDebugBuilds()
        {
            WithIsolatedLog((probe, directory) =>
            {
                probe.Initialize();
                probe.SetMinimumLevel(LogLevel.Debug);
                probe.WriteTraceOutput();
                var entries = probe.ReadRecentEntries(20);
                Assert.Contains(entries, line => line.Contains("trace output"));
#if DEBUG
                Assert.Contains(entries, line => line.Contains("debug output"));
#endif
                Assert.Single(entries.Where(line => line.Contains("trace output")));
            });
        }

        [Fact]
        public void RepeatedLogConstructionDoesNotReplayPreviouslyLoggedMessages()
        {
            WithIsolatedLog((probe, directory) => Assert.Equal(1, probe.RepeatedConstructionDiagnosticCount()));
        }

        private static void WithIsolatedLog(Action<LoggingProbe, string> check)
        {
            var directory = Path.Combine(Path.GetTempPath(), "warehouse-logging-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var originalDirectory = Directory.GetCurrentDirectory();
            var assemblyPath = new Uri(typeof(LoggingTests).Assembly.CodeBase).LocalPath;
            var domain = AppDomain.CreateDomain("Logging-" + Guid.NewGuid().ToString("N"), null,
                new AppDomainSetup
                {
                    ApplicationBase = Path.GetDirectoryName(assemblyPath),
                    ConfigurationFile = assemblyPath + ".config"
                });
            try
            {
                Directory.SetCurrentDirectory(directory);
                var probe = (LoggingProbe)domain.CreateInstanceFromAndUnwrap(
                    assemblyPath, typeof(LoggingProbe).FullName);
                check(probe, directory);
            }
            finally
            {
                Directory.SetCurrentDirectory(originalDirectory);
                AppDomain.Unload(domain);
                Directory.Delete(directory, true);
            }
        }
    }

    public class LoggingProbe : MarshalByRefObject
    {
        public void Initialize() { new Log(NullLogger<Log>.Instance); }
        public void InitializeConsole() { new Log(); }
        public void Write() { Log.LogMessage(LogLevel.Information, "Tests", "diagnostic"); }
        public void WriteConcurrently()
        {
            Parallel.For(0, 30, index => Log.LogMessage(LogLevel.Information, "Tests", "parallel diagnostic " + index));
        }
        public void WriteException()
        {
            Log.LogException(new InvalidOperationException("private-password-value"), "Tests");
        }
        public void WriteDetailedException()
        {
            var inner = new ArgumentException("private-password-value");
            try { throw new InvalidOperationException("private-password-value", inner); }
            catch (Exception exception) { Log.LogException(exception, "Tests"); }
        }
        public void SetMinimumLevel(LogLevel level) { Log.MinimumLevel = level; }
        public void WriteAt(LogLevel level, string message) { Log.LogMessage(level, "Tests", message); }
        public void WriteTraceOutput()
        {
            System.Diagnostics.Trace.WriteLine("trace output");
            System.Diagnostics.Debug.WriteLine("debug output");
        }
        public string[] ReadRecentEntries(int maxEntries) { return Log.ReadRecentEntries(maxEntries); }
        public string GetLogFilePath() { return Log.CurrentLogFilePath; }
        public int RepeatedConstructionDiagnosticCount()
        {
            var logger = new CountingLogger();
            new Log(logger);
            Log.LogMessage(LogLevel.Information, "Tests", "single diagnostic");
            new Log(logger);
            return logger.SingleDiagnosticCount;
        }
        public bool ConsoleWriterReceivesLaterLogs()
        {
            new Log();
            var writer = new RecordingTextWriter();
            Console.SetOut(writer);
            Log.LogMessage(LogLevel.Information, "Tests", "writer rebound diagnostic");
            return writer.WaitForMessage("writer rebound diagnostic", TimeSpan.FromSeconds(3));
        }
        public override object InitializeLifetimeService() { return null; }

        private sealed class CountingLogger : ILogger<Log>
        {
            public int SingleDiagnosticCount;
            public IDisposable BeginScope<TState>(TState state) { return null; }
            public bool IsEnabled(LogLevel logLevel) { return true; }
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
                Func<TState, Exception, string> formatter)
            {
                if (formatter(state, exception).Contains("single diagnostic")) SingleDiagnosticCount++;
            }
        }

        private sealed class RecordingTextWriter : StringWriter
        {
            private readonly System.Threading.ManualResetEvent messageWritten = new System.Threading.ManualResetEvent(false);
            private string lastLine;
            public override void WriteLine(string value)
            {
                lastLine = value;
                if (value != null && value.Contains("writer rebound diagnostic")) messageWritten.Set();
                base.WriteLine(value);
            }
            public bool WaitForMessage(string expected, TimeSpan timeout)
            {
                return messageWritten.WaitOne(timeout) && lastLine != null && lastLine.Contains(expected);
            }
        }
    }
}
