using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using LMCIS;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;
using Xunit;

namespace TestController
{
    [Collection("Logging")]
    public class DevToolDiagnosticsUiTests
    {
        [Fact]
        public void DatabaseCheckRunsInBackgroundRejectsDuplicatesAndRestoresControls()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                int uiThread = Thread.CurrentThread.ManagedThreadId;
                int factoryCalls = 0;
                using (var database = new BlockingDatabase())
                using (var form = new DevTool(null, new DevelopmentDiagnostics(() =>
                {
                    Interlocked.Increment(ref factoryCalls);
                    return database;
                }, () => true), () => true))
                {
                    var handle = form.Handle;
                    Assert.Equal(0, factoryCalls);
                    Task pending = form.RunDatabaseCheckAsync();
                    try
                    {
                        Assert.True(database.Entered.Wait(TimeSpan.FromSeconds(3)));
                        Assert.NotEqual(uiThread, database.QueryThread);
                        Assert.False(Find<Button>(form, "CheckDatabase").Enabled);
                        Assert.True(form.RunDatabaseCheckAsync().IsCompleted);
                        Assert.Equal(1, factoryCalls);
                    }
                    finally { database.Release.Set(); }
                    PumpUntil(pending);
                    Assert.False(pending.IsFaulted);
                    Assert.True(Find<Button>(form, "CheckDatabase").Enabled);
                    Assert.Contains("healthy", Find<TextBox>(form, "DiagnosticOutput").Text);
                    Assert.Equal(1, database.DisposeCount);
                }
            });
        }

        [Fact]
        public void ClosingToolsWhileCheckRunsStillReleasesConnection()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var database = new BlockingDatabase())
                using (var form = new DevTool(null,
                    new DevelopmentDiagnostics(() => database, () => true), () => true))
                {
                    var handle = form.Handle;
                    Task pending = form.RunDatabaseCheckAsync();
                    try
                    {
                        Assert.True(database.Entered.Wait(TimeSpan.FromSeconds(3)));
                        form.Dispose();
                    }
                    finally { database.Release.Set(); }
                    PumpUntil(pending);
                    Assert.False(pending.IsFaulted);
                    Assert.Equal(1, database.DisposeCount);
                }
            });
        }

        [Fact]
        public void DevelopmentModeOffPreventsExplicitChecks()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var form = new DevTool(null,
                    new DevelopmentDiagnostics(() => throw new InvalidOperationException("Must not connect."), () => true),
                    () => false))
                {
                    Assert.True(form.RunDatabaseCheckAsync().IsCompleted);
                    Assert.False(Find<TabControl>(form, "DeveloperTabs").Enabled);
                    Assert.Contains("disabled", Find<Label>(form, "DeveloperStatus").Text);
                }
            });
        }

        [Fact]
        public void LoggingTabDisplaysNewEventsAndChangesMinimumLevel()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                var previous = Log.MinimumLevel;
                try
                {
                    Log.MinimumLevel = LogLevel.Information;
                    using (var form = new DevTool(null, null, () => true))
                    {
                        var tabs = Find<TabControl>(form, "DeveloperTabs");
                        form.Show();
                        tabs.SelectedTab = (TabPage)form.Controls.Find("LoggingTab", true)[0];
                        Find<Button>(form, "WriteSampleLog").PerformClick();
                        Assert.Contains("Diagnostic sample event", Find<TextBox>(form, "RecentLogs").Text);
                        Find<TextBox>(form, "LogTextFilter").Text = "no-entry-matches-this-filter";
                        Assert.Empty(Find<TextBox>(form, "RecentLogs").Text);
                        Find<TextBox>(form, "LogTextFilter").Clear();
                        Assert.Contains("Diagnostic sample event", Find<TextBox>(form, "RecentLogs").Text);
                        Find<ComboBox>(form, "LogMinimumLevel").SelectedItem = LogLevel.Debug;
                        Assert.Equal(LogLevel.Debug, Log.MinimumLevel);
                        form.Close();
                    }
                }
                finally { Log.MinimumLevel = previous; }
            });
        }

        private static T Find<T>(Control form, string name) where T : Control =>
            (T)Assert.Single(form.Controls.Find(name, true));

        private static void PumpUntil(Task pending)
        {
            var timer = Stopwatch.StartNew();
            while (!pending.IsCompleted && timer.Elapsed < TimeSpan.FromSeconds(5))
            {
                Application.DoEvents();
                Thread.Yield();
            }
            Assert.True(pending.IsCompleted, "The diagnostic did not complete.");
        }

        private sealed class BlockingDatabase : IDatabase, IDisposable
        {
            public readonly ManualResetEventSlim Entered = new ManualResetEventSlim();
            public readonly ManualResetEventSlim Release = new ManualResetEventSlim();
            public int QueryThread;
            public int DisposeCount;
            public object ExecuteScalarCommand(string sql, Dictionary<string, object> parameters)
            {
                Assert.Equal("SELECT 1", sql);
                QueryThread = Thread.CurrentThread.ManagedThreadId;
                Entered.Set();
                if (!Release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
                return 1;
            }
            public void Dispose() { Interlocked.Increment(ref DisposeCount); }
            void IDisposable.Dispose() { Entered.Dispose(); Release.Dispose(); }
            public void ExecuteInTransaction(Action action) => throw new NotSupportedException();
            public void ExecuteNonQueryCommand(string sql, Dictionary<string, object> parameters) => throw new NotSupportedException();
            public MySqlDataReader ExecuteReaderCommand(string sql, Dictionary<string, object> parameters) => throw new NotSupportedException();
            public MySqlCommand CreateCommand(string sql, Dictionary<string, object> parameters) => throw new NotSupportedException();
            public void ExecuteNonQuery(MySqlCommand command) => throw new NotSupportedException();
            public DataTable ExecuteDataTable(string sql, Dictionary<string, object> parameters) => throw new NotSupportedException();
            public DataTable ExecuteDataTable(string sql) => throw new NotSupportedException();
            public object ExecuteScalar(string sql) => throw new NotSupportedException();
            public string ExecuteScalarCommand(string sql) => throw new NotSupportedException();
            public object ExecuteCommand(string sql, Dictionary<string, object> parameters, Func<MySqlCommand, object> execute) => throw new NotSupportedException();
        }
    }
}
