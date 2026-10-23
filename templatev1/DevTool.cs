using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LMCIS.controller;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Logging;

namespace LMCIS
{
    public partial class DevTool : Form
    {
        private readonly Func<bool> developmentMode;
        private readonly DevelopmentDiagnostics diagnostics;
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, Name = "DeveloperTabs" };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(8), Name = "DeveloperStatus" };
        private readonly TextBox diagnosticOutput = OutputBox("DiagnosticOutput");
        private readonly TextBox logOutput = OutputBox("RecentLogs");
        private readonly Button checkDatabase = ActionButton("Check database", "CheckDatabase");
        private readonly CheckBox showConsole = new CheckBox { Text = "Show logging console", AutoSize = true, Name = "ShowLoggingConsole" };
        private readonly CheckBox autoRefresh = new CheckBox { Text = "Auto refresh", AutoSize = true, Name = "AutoRefreshLogs" };
        private readonly TextBox logFilter = new TextBox { Width = 160, Name = "LogTextFilter" };
        private readonly ComboBox minimumLevel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125, Name = "LogMinimumLevel" };
        private readonly TextBox password = new TextBox { UseSystemPasswordChar = true, Dock = DockStyle.Fill, Name = "PasswordToHash" };
        private readonly TextBox hash = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Name = "PasswordHash" };
        private readonly TextBox accountId = new TextBox { Dock = DockStyle.Fill, Name = "ResetAccountId" };
        private readonly TextBox newPassword = new TextBox { UseSystemPasswordChar = true, Dock = DockStyle.Fill, Name = "ResetNewPassword" };
        private readonly Button hashPassword = ActionButton("Hash password", "HashPassword");
        private readonly Button resetPassword = ActionButton("Update one account", "ResetPassword");
        private readonly Timer refreshTimer;
        private bool diagnosticPending;
        private bool passwordPending;
        private bool changingConsole;

        public DevTool() : this(null) { }

        public DevTool(string initialRole) : this(initialRole, null, Configuration.IsDevMode) { }

        internal DevTool(string initialRole, DevelopmentDiagnostics diagnostics, Func<bool> developmentMode)
        {
            this.developmentMode = developmentMode ?? throw new ArgumentNullException(nameof(developmentMode));
            this.diagnostics = diagnostics ?? new DevelopmentDiagnostics(isDevMode: developmentMode);
            InitializeComponent();
            Controls.Add(tabs);
            Controls.Add(status);
            BuildAccountTab(initialRole);
            BuildDiagnosticsTab();
            BuildLoggingTab();
            BuildPasswordTab();
            tabs.Enabled = developmentMode();
            status.Text = tabs.Enabled
                ? "Developer mode is enabled. Checks use a separate connection and do not change application data."
                : "Developer mode is disabled. Enable DevMode in your local settings, then reopen these tools.";
            refreshTimer = new Timer(components) { Interval = 1000 };
            refreshTimer.Tick += (sender, args) =>
            {
                if (tabs.SelectedTab?.Name == "LoggingTab" && autoRefresh.Checked) RefreshLogs();
            };
            refreshTimer.Start();
            tabs.SelectedIndexChanged += (sender, args) =>
            {
                if (tabs.SelectedTab?.Name == "LoggingTab") RefreshLogs();
            };
        }

        private void BuildAccountTab(string role)
        {
            var page = AddTab("Account shortcuts", "AccountShortcutsTab");
            page.Controls.Add(new DevelopmentAccountsPanel(role, DevelopmentAccountStore.Default, developmentMode));
        }

        private void BuildDiagnosticsTab()
        {
            var page = AddTab("Checks", "DiagnosticsTab");
            var actions = Toolbar();
            actions.Controls.Add(checkDatabase);
            var runtime = ActionButton("Runtime information", "RuntimeInformation");
            var copy = ActionButton("Copy results", "CopyDiagnostics");
            actions.Controls.Add(runtime);
            actions.Controls.Add(copy);
            page.Controls.Add(diagnosticOutput);
            page.Controls.Add(actions);
            checkDatabase.Click += async (sender, args) => await RunDatabaseCheckAsync();
            runtime.Click += (sender, args) => ShowRuntimeInformation();
            copy.Click += (sender, args) => CopyText(diagnosticOutput.Text);
            ShowRuntimeInformation();
        }

        private void BuildLoggingTab()
        {
            var page = AddTab("Logging", "LoggingTab");
            var actions = Toolbar();
            showConsole.Checked = DiagnosticsConsole.Shared.IsVisible;
            actions.Controls.Add(showConsole);
            actions.Controls.Add(new Label { Text = "Minimum level", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            minimumLevel.Items.AddRange(Enum.GetValues(typeof(LogLevel)).Cast<object>().ToArray());
            minimumLevel.SelectedItem = Log.MinimumLevel;
            actions.Controls.Add(minimumLevel);
            actions.Controls.Add(new Label { Text = "Contains", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            actions.Controls.Add(logFilter);
            actions.Controls.Add(autoRefresh);
            var refresh = ActionButton("Refresh", "RefreshLogs");
            var copy = ActionButton("Copy visible logs", "CopyLogs");
            var sample = ActionButton("Write sample event", "WriteSampleLog");
            var folder = ActionButton("Open log folder", "OpenLogFolder");
            actions.Controls.AddRange(new Control[] { refresh, copy, sample, folder });
            page.Controls.Add(logOutput);
            page.Controls.Add(actions);
            refresh.Click += (sender, args) => RefreshLogs();
            logFilter.TextChanged += (sender, args) => RefreshLogs();
            copy.Click += (sender, args) => CopyText(logOutput.Text);
            sample.Click += (sender, args) =>
            {
                Log.LogMessage(LogLevel.Information, "Developer Tools", "Diagnostic sample event.");
                RefreshLogs();
            };
            folder.Click += (sender, args) => OpenLogFolder();
            showConsole.CheckedChanged += (sender, args) => ToggleConsole();
            minimumLevel.SelectedIndexChanged += (sender, args) =>
            {
                if (minimumLevel.SelectedItem is LogLevel level) Log.MinimumLevel = level;
                RefreshLogs();
            };
            RefreshLogs();
        }

        private void BuildPasswordTab()
        {
            var page = AddTab("Password tools", "PasswordToolsTab");
            var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddField(layout, 0, "Password to hash", password);
            AddField(layout, 1, "Generated hash", hash);
            var hashActions = Toolbar();
            hashActions.Dock = DockStyle.Fill;
            var copyHash = ActionButton("Copy hash", "CopyHash");
            hashActions.Controls.AddRange(new Control[] { hashPassword, copyHash });
            layout.Controls.Add(hashActions, 1, 2);
            AddField(layout, 3, "Account ID", accountId);
            AddField(layout, 4, "New password", newPassword);
            layout.Controls.Add(resetPassword, 1, 5);
            layout.Controls.Add(new Label { Text = "Only the account you enter is updated. This does not create shortcut mappings.", AutoSize = true }, 1, 6);
            page.Controls.Add(layout);
            copyHash.Click += (sender, args) => CopyText(hash.Text);
            hashPassword.Click += async (sender, args) =>
            {
                if (string.IsNullOrWhiteSpace(password.Text)) { status.Text = "Enter a password to hash."; return; }
                string input = password.Text;
                await RunPasswordOperationAsync(() => DevTools.HashPassword(input), value =>
                {
                    hash.Text = value;
                    password.Clear();
                    status.Text = "Password hashed. Use Copy hash to copy the result.";
                });
            };
            resetPassword.Click += async (sender, args) =>
            {
                string id = accountId.Text.Trim();
                string input = newPassword.Text;
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(input))
                { status.Text = "Enter an account ID and its new password."; return; }
                if (MessageBox.Show(this, "Update the password for the account you entered?", "Change one password",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                await RunPasswordOperationAsync(() =>
                {
                    using (var tools = new DevTools())
                        return tools.DeveloperToolForgetPassword(id, input) ? "updated" : "unchanged";
                }, result =>
                {
                    newPassword.Clear();
                    status.Text = result == "updated" ? "The account password was updated."
                        : "No account was updated. Check the account ID and try again.";
                });
            };
        }

        internal async Task RunDatabaseCheckAsync()
        {
            if (diagnosticPending || !developmentMode()) return;
            diagnosticPending = true;
            checkDatabase.Enabled = false;
            status.Text = "Checking the configured database…";
            try
            {
                var result = await Task.Run(() => diagnostics.CheckDatabase());
                Log.LogMessage(result.Success ? LogLevel.Information : LogLevel.Warning, "Developer checks",
                    result.Category + " completed in " + result.ElapsedMilliseconds + " ms.");
                if (IsDisposed || Disposing) return;
                diagnosticOutput.Text = result.Summary + Environment.NewLine + "Elapsed: " + result.ElapsedMilliseconds +
                    " ms" + Environment.NewLine + string.Join(Environment.NewLine, result.Details ?? new string[0]);
                status.Text = result.Summary;
            }
            catch (Exception error)
            {
                Log.LogException(error, "Developer checks");
                if (!IsDisposed && !Disposing) status.Text = "The check could not finish. Review the log for details.";
            }
            finally
            {
                diagnosticPending = false;
                if (!IsDisposed && !Disposing) checkDatabase.Enabled = developmentMode();
            }
        }

        private async Task RunPasswordOperationAsync(Func<string> operation, Action<string> completed)
        {
            if (passwordPending || !developmentMode()) return;
            passwordPending = true;
            hashPassword.Enabled = resetPassword.Enabled = false;
            var timer = Stopwatch.StartNew();
            try
            {
                string result = await Task.Run(operation);
                if (!IsDisposed && !Disposing) completed(result);
                Log.LogMessage(LogLevel.Information, "Developer Tools", "Password operation completed in " + timer.ElapsedMilliseconds + " ms.");
            }
            catch (Exception error)
            {
                Log.LogException(error, "Developer password tools");
                if (!IsDisposed && !Disposing) status.Text = "The password operation failed. Check the inputs and application log.";
            }
            finally
            {
                passwordPending = false;
                if (!IsDisposed && !Disposing) hashPassword.Enabled = resetPassword.Enabled = developmentMode();
            }
        }

        private void ShowRuntimeInformation()
        {
            diagnosticOutput.Text = "Application: " + Application.ProductVersion + Environment.NewLine +
                ".NET runtime: " + Environment.Version + Environment.NewLine +
                "Process: " + (Environment.Is64BitProcess ? "64 bit" : "32 bit") + Environment.NewLine +
                "Managed memory: " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " MB" + Environment.NewLine +
                "Developer mode: " + developmentMode() + Environment.NewLine +
                "Current log: " + Log.CurrentLogFilePath;
        }

        private void ToggleConsole()
        {
            if (changingConsole) return;
            if (DiagnosticsConsole.Shared.TrySetVisible(showConsole.Checked))
                status.Text = showConsole.Checked ? "The logging console is visible." : "The logging console is hidden. File logging continues.";
            else
            {
                changingConsole = true;
                showConsole.Checked = DiagnosticsConsole.Shared.IsVisible;
                changingConsole = false;
                status.Text = "Console visibility could not change. Recent and file logs are still available.";
            }
        }

        private void RefreshLogs()
        {
            string filter = logFilter.Text;
            var entries = Log.ReadRecentEntries(300).Where(entry => string.IsNullOrEmpty(filter) ||
                entry.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            var text = string.Join(Environment.NewLine, entries);
            if (logOutput.Text == text) return;
            logOutput.Text = text;
            logOutput.SelectionStart = logOutput.TextLength;
            logOutput.ScrollToCaret();
        }

        private void CopyText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) { status.Text = "There is no output to copy yet."; return; }
            try { Clipboard.SetText(text); status.Text = "Copied to the clipboard."; }
            catch (Exception error) { Log.LogException(error, "Developer clipboard"); status.Text = "Clipboard is busy. Try again."; }
        }

        private void OpenLogFolder()
        {
            try
            {
                string directory = Path.GetDirectoryName(Log.CurrentLogFilePath);
                Directory.CreateDirectory(directory);
                Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
            }
            catch (Exception error) { Log.LogException(error, "Developer log folder"); status.Text = "The log folder could not be opened."; }
        }

        private TabPage AddTab(string title, string name)
        {
            var page = new TabPage(title) { Name = name, Padding = new Padding(8), AutoScroll = true };
            tabs.TabPages.Add(page);
            return page;
        }

        private static FlowLayoutPanel Toolbar() => new FlowLayoutPanel
        { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(4) };

        private static Button ActionButton(string title, string name) => new Button
        { Text = title, Name = name, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };

        private static TextBox OutputBox(string name) => new TextBox
        { Name = name, Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both,
            WordWrap = false, Font = new Font("Consolas", 10F) };

        private static void AddField(TableLayoutPanel layout, int row, string title, Control input)
        {
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(input, 1, row);
        }
    }
}
