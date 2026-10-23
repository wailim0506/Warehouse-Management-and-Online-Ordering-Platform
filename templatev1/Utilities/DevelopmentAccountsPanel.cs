using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LMCIS.controller.Utilities;

namespace LMCIS
{
    public sealed class DevelopmentAccountsPanel : UserControl
    {
        private readonly ComboBox roles = new ComboBox();
        private readonly TextBox userId = new TextBox();
        private readonly TextBox password = new TextBox();
        private readonly Label status = new Label();
        private readonly DevelopmentAccountStore store;
        private readonly Func<bool> developmentModeEnabled;
        private readonly Button save = new Button { Text = "Save shortcut", AutoSize = true, Name = "SaveShortcut" };
        private readonly Button clear = new Button { Text = "Clear saved shortcut", AutoSize = true, Name = "ClearShortcut" };

        public DevelopmentAccountsPanel(string initialRole = null)
            : this(initialRole, DevelopmentAccountStore.Default, Configuration.IsDevMode)
        {
        }

        public DevelopmentAccountsPanel(string initialRole, DevelopmentAccountStore accountStore, Func<bool> isDevelopmentModeEnabled)
        {
            store = accountStore ?? throw new ArgumentNullException(nameof(accountStore));
            developmentModeEnabled = isDevelopmentModeEnabled ?? throw new ArgumentNullException(nameof(isDevelopmentModeEnabled));
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 5,
                Padding = new Padding(4)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.Controls.Add(new Label { Text = "Developer role", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            roles.DropDownStyle = ComboBoxStyle.DropDownList;
            roles.Dock = DockStyle.Fill;
            roles.Name = "DevelopmentAccountRole";
            roles.Items.AddRange(DevelopmentAccounts.Roles.Cast<object>().ToArray());
            layout.Controls.Add(roles, 1, 0);
            layout.Controls.Add(new Label { Text = "User ID", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            userId.Dock = DockStyle.Fill;
            userId.Name = "DevelopmentAccountUserId";
            layout.Controls.Add(userId, 1, 1);
            layout.Controls.Add(new Label { Text = "Password", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            password.Dock = DockStyle.Fill;
            password.Name = "DevelopmentAccountPassword";
            password.UseSystemPasswordChar = true;
            layout.Controls.Add(password, 1, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            actions.Controls.Add(save);
            actions.Controls.Add(clear);
            layout.Controls.Add(actions, 1, 3);
            status.AutoSize = true;
            status.Name = "DevelopmentAccountStatus";
            status.ForeColor = SystemColors.ControlText;
            status.MaximumSize = new Size(520, 0);
            layout.Controls.Add(status, 1, 4);
            Controls.Add(layout);
            roles.SelectedIndexChanged += (sender, args) => LoadSelectedRole();
            save.Click += SaveSelectedRole;
            clear.Click += ClearSelectedRole;
            var selected = initialRole == null ? -1 : Array.IndexOf(DevelopmentAccounts.Roles.ToArray(), initialRole);
            roles.SelectedIndex = selected >= 0 ? selected : 0;
            LoadSelectedRole();
        }

        private void LoadSelectedRole()
        {
            var role = roles.SelectedItem as string;
            userId.Clear();
            password.Clear();
            if (role == null) return;
            if (!developmentModeEnabled())
            {
                save.Enabled = false;
                clear.Enabled = false;
                status.Text = "Developer mode is disabled. Enable it to view or manage shortcuts.";
                return;
            }
            save.Enabled = true;
            clear.Enabled = true;
            try
            {
                bool localStoreCorrupt;
                var login = store.Get(role, true, out localStoreCorrupt);
                if (localStoreCorrupt)
                {
                    status.Text = "The saved accounts file could not be read and was left unchanged. Move or repair this file: " + store.FilePath +
                        (login == null ? " No settings fallback is available." : " A configured settings fallback is available.");
                    if (login == null) return;
                    userId.Text = login.UserId;
                    password.Text = login.Password;
                    return;
                }
                if (login != null)
                {
                    userId.Text = login.UserId;
                    password.Text = login.Password;
                    status.Text = "A shortcut is available for this role. Password is hidden while typing.";
                }
                else status.Text = "No saved shortcut or configured fallback exists for this role.";
            }
            catch (InvalidOperationException)
            {
                userId.Clear();
                password.Clear();
                status.Text = "The saved accounts file could not be read and was left unchanged. Move or repair this file, then reopen the panel: " + store.FilePath;
            }
            catch
            {
                userId.Clear();
                password.Clear();
                status.Text = "Could not read saved accounts. Check this local file, which remains unchanged: " + store.FilePath;
            }
        }

        private void SaveSelectedRole(object sender, EventArgs args)
        {
            if (!developmentModeEnabled()) { LoadSelectedRole(); return; }
            var role = roles.SelectedItem as string;
            try
            {
                store.Save(role, userId.Text, password.Text);
                status.Text = "Shortcut saved for this Windows account.";
            }
            catch (ArgumentException)
            {
                status.Text = "Enter a user ID and password, then save again.";
            }
            catch (InvalidOperationException ex)
            {
                status.Text = ex.Message;
            }
            catch
            {
                status.Text = "Could not save the shortcut. Check the local developer accounts file and try again.";
            }
        }

        private void ClearSelectedRole(object sender, EventArgs args)
        {
            if (!developmentModeEnabled()) { LoadSelectedRole(); return; }
            var role = roles.SelectedItem as string;
            try
            {
                store.Clear(role);
                userId.Clear();
                password.Clear();
                status.Text = "Saved shortcut cleared. A configured settings fallback may still be available.";
            }
            catch (InvalidOperationException ex)
            {
                status.Text = ex.Message;
            }
            catch
            {
                status.Text = "Could not clear the shortcut. Check the local developer accounts file and try again.";
            }
        }
    }
}
