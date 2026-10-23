using System;
using System.Linq;
using System.Windows.Forms;
using LMCIS;
using LMCIS.controller.Utilities;
using Xunit;

namespace TestController
{
    [Collection("Logging")]
    public class WinFormsDiagnosticsTests
    {
        [Fact]
        public void ViewLifecycleLogsTypeAndDurationWithoutWindowCaption()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var diagnostics = new WinFormsDiagnostics(_ => { }, false))
                using (var form = new DiagnosticProbeForm { Text = "private-window-caption" })
                {
                    diagnostics.Track(form);
                    form.RaiseShown();
                    form.RaiseClosed();
                    var entries = Log.ReadRecentEntries();
                    Assert.Contains(entries, value => value.Contains("DiagnosticProbeForm") && value.Contains("opened"));
                    Assert.Contains(entries, value => value.Contains("DiagnosticProbeForm") && value.Contains("ms"));
                    Assert.DoesNotContain(entries, value => value.Contains("private-window-caption"));
                }
            });
        }

        [Fact]
        public void DisposingMonitorDetachesFormEvents()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var form = new DiagnosticProbeForm())
                {
                    var diagnostics = new WinFormsDiagnostics(_ => { }, false);
                    diagnostics.Track(form);
                    diagnostics.Dispose();
                    int count = Log.ReadRecentEntries(1000).Length;
                    form.RaiseShown();
                    form.RaiseClosed();
                    Assert.Equal(count, Log.ReadRecentEntries(1000).Length);
                    diagnostics.Dispose();
                }
            });
        }

        [Fact]
        public void UiErrorsProduceSafeDiagnosticsAndAnActionableNotification()
        {
            int notifications = 0;
            using (var diagnostics = new WinFormsDiagnostics(message =>
            {
                notifications++;
                Assert.Contains("log", message.ToLowerInvariant());
            }, false))
            {
                diagnostics.HandleUiException(new InvalidOperationException("password=private-error-value"));
                var entries = Log.ReadRecentEntries();
                Assert.Equal(1, notifications);
                Assert.Contains(entries, value => value.Contains("WinForms UI") && value.Contains("InvalidOperationException"));
                Assert.DoesNotContain(entries, value => value.Contains("private-error-value"));
            }
        }

        [Fact]
        public void UiErrorNoticePointsToReachableLogFileWithoutRequiringDeveloperTools()
        {
            string notice = null;
            using (var diagnostics = new WinFormsDiagnostics(message => notice = message, false))
                diagnostics.HandleUiException(new InvalidOperationException("failure"));

            Assert.Contains(Log.CurrentLogFilePath, notice);
            Assert.DoesNotContain("Developer Tools", notice);
        }

        private sealed class DiagnosticProbeForm : Form
        {
            public void RaiseShown() => OnShown(EventArgs.Empty);
            public void RaiseClosed() => OnFormClosed(new FormClosedEventArgs(CloseReason.UserClosing));
        }
    }
}
