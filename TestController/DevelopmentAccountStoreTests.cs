using System;
using System.Collections.Specialized;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LMCIS;
using Xunit;

namespace TestController
{
    public class DevelopmentAccountStoreTests
    {
        [Fact]
        public void Roles_AreStableAndCoverSupportedShortcuts()
        {
            Assert.Equal(new[] { "Customer", "LmCustomer", "SalesManager", "OrderClerk", "Storeman",
                "DepartmentManager", "Delivery", "GoodsInward" }, DevelopmentAccounts.Roles);
        }

        [Fact]
        public void Save_EncryptsWholeFileAndRoundTripsCredentials()
        {
            var directory = Path.Combine(Path.GetTempPath(), "LMCIS-DevAccounts-Dpapi-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "accounts.dat");
            try
            {
                var store = new DevelopmentAccountStore(path);
                store.Save("SalesManager", "dev-user-1729", "secret-9234");
                var bytes = File.ReadAllBytes(path);
                var content = Encoding.UTF8.GetString(bytes);
                Assert.DoesNotContain("dev-user-1729", content);
                Assert.DoesNotContain("secret-9234", content);
                var login = store.Get("SalesManager", true);
                Assert.Equal("dev-user-1729", login.UserId);
                Assert.Equal("secret-9234", login.Password);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void SaveAndClear_PreserveOtherRoles_AndUnknownRolesAreRejected()
        {
            WithStore((store, _) =>
            {
                store.Save("SalesManager", "sales", "pw1");
                store.Save("Storeman", "stock", "pw2");
                store.Clear("SalesManager");
                Assert.Null(store.Get("SalesManager", true));
                Assert.Equal("stock", store.Get("Storeman", true).UserId);
                Assert.Throws<ArgumentException>(() => store.Save("Unknown", "id", "pw"));
            });
        }

        [Fact]
        public void Get_UsesSettingsAsFallbackAndDevelopmentGatePrecedesAllSources()
        {
            WithStore((store, _) =>
            {
                var settings = new NameValueCollection
                {
                    ["DemoLogin.Delivery.UserId"] = "config-user",
                    ["DemoLogin.Delivery.Password"] = "config-password"
                };
                var configured = new DevelopmentAccountStore(store.FilePath, Identity, Identity, settings);
                Assert.Equal("config-user", configured.Get("Delivery", true).UserId);
                Assert.Null(configured.Get("Delivery", false));
                configured.Save("Delivery", "local-user", "local-password");
                Assert.Null(configured.Get("Delivery", false));
                Assert.Equal("local-user", configured.Get("Delivery", true).UserId);
            });
        }

        [Fact]
        public void CorruptFileDoesNotExposeOrOverwriteExistingData()
        {
            WithStore((store, path) =>
            {
                File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
                Assert.Null(store.Get("Customer", true));
                Assert.Throws<InvalidOperationException>(() => store.Save("Customer", "id", "pw"));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            });
        }

        [Fact]
        public void Panel_DisablesAndDoesNotLoadConfiguredCredentialsWhenDevelopmentModeIsOff()
        {
            WithStore((_, path) =>
            {
                var settings = new NameValueCollection
                {
                    ["DemoLogin.Customer.UserId"] = "must-not-display",
                    ["DemoLogin.Customer.Password"] = "must-not-display-password"
                };
                var store = new DevelopmentAccountStore(path, Identity, Identity, settings);
                Exception failure = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var panel = new DevelopmentAccountsPanel("Customer", store, () => false))
                        {
                            Assert.Equal(string.Empty, panel.Controls.Find("DevelopmentAccountUserId", true)[0].Text);
                            Assert.Equal(string.Empty, panel.Controls.Find("DevelopmentAccountPassword", true)[0].Text);
                            Assert.False(panel.Controls.Find("SaveShortcut", true)[0].Enabled);
                            Assert.False(panel.Controls.Find("ClearShortcut", true)[0].Enabled);
                            Assert.Contains("disabled", panel.Controls.Find("DevelopmentAccountStatus", true)[0].Text);
                        }
                    }
                    catch (Exception ex) { failure = ex; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (failure != null) throw failure;
            });
        }

        [Fact]
        public void Panel_ShowsRecoverableStatusInsteadOfThrowingWhenSavedFileIsCorrupt()
        {
            WithStore((_, path) =>
            {
                File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
                var settings = new NameValueCollection
                {
                    ["DemoLogin.Customer.UserId"] = "config-fallback",
                    ["DemoLogin.Customer.Password"] = "fallback-password"
                };
                var store = new DevelopmentAccountStore(path, Identity, Identity, settings);
                Exception failure = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var panel = new DevelopmentAccountsPanel("Customer", store, () => true))
                        {
                            Assert.Equal("config-fallback", panel.Controls.Find("DevelopmentAccountUserId", true)[0].Text);
                            Assert.Equal("fallback-password", panel.Controls.Find("DevelopmentAccountPassword", true)[0].Text);
                            Assert.Contains(path, panel.Controls.Find("DevelopmentAccountStatus", true)[0].Text);
                            Assert.Contains("left unchanged", panel.Controls.Find("DevelopmentAccountStatus", true)[0].Text);
                            Assert.Contains("fallback is available", panel.Controls.Find("DevelopmentAccountStatus", true)[0].Text);
                        }
                    }
                    catch (Exception ex) { failure = ex; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (failure != null) throw failure;
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            });
        }

        private static byte[] Identity(byte[] value) => value;

        private static void WithStore(Action<DevelopmentAccountStore, string> action)
        {
            var directory = Path.Combine(Path.GetTempPath(), "LMCIS-DevAccounts-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "accounts.dat");
            try
            {
                action(new DevelopmentAccountStore(path, Identity, Identity, new NameValueCollection()), path);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
