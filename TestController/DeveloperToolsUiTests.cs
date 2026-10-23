using System;
using System.Collections.Specialized;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using LMCIS;
using LMCIS.System_page;
using Xunit;

namespace TestController
{
    public class DeveloperToolsUiTests
    {
        [Fact]
        public void UnmodifiedShortcutDoesNotReplaceRememberedCredentialsButManualEditsCanBeRemembered()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                var persisted = new List<string[]>();
                using (var form = new Login(() => true, role => ConfiguredLogin(role), role => { },
                    (user, pass) => persisted.Add(new[] { user, pass })))
                {
                    Find<CheckBox>(form, "chkRememberMe").Checked = true;
                    Invoke(form, "SetDevelopmentLogin", "SalesManager");
                    typeof(Login).GetField("IsLogin", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, true);
                    Invoke(form, "rememberMe");
                    Assert.Empty(persisted);

                    Find<TextBox>(form, "tbPassword").Text = "manually-entered-password";
                    Invoke(form, "rememberMe");
                    Assert.Equal(new[] { "local-demo", "manually-entered-password" }, Assert.Single(persisted));
                }
            });
        }

        [Fact]
        public void MissingShortcutOffersSetupAndUsesSavedCredentialsImmediately()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                DevelopmentLogin saved = null;
                string configuredRole = null;
                using (var form = new Login(() => true, role => saved, role =>
                {
                    configuredRole = role;
                    saved = ConfiguredLogin(role);
                }))
                {
                    Invoke(form, "ConfigureDevelopmentShortcuts");
                    Assert.True(Find<Button>(form, "btnTest2").Enabled);
                    Assert.Contains("set up", Find<Button>(form, "btnTest2").Text.ToLowerInvariant());
                    Invoke(form, "SetDevelopmentLogin", "SalesManager");
                    Assert.Equal("SalesManager", configuredRole);
                    Assert.Equal("local-demo", Find<TextBox>(form, "tbUsername").Text);
                    Assert.Equal("local-secret", Find<TextBox>(form, "tbPassword").Text);
                    Assert.DoesNotContain("set up", Find<Button>(form, "btnTest2").Text.ToLowerInvariant());
                }
            });
        }

        [Fact]
        public void DevelopmentModeOffNeverLoadsCredentialsOrOpensSetup()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var form = new Login(() => false,
                    role => throw new InvalidOperationException("Credentials must not be read."),
                    role => throw new InvalidOperationException("Setup must stay closed.")))
                {
                    Invoke(form, "ConfigureDevelopmentShortcuts");
                    Assert.False(Find<Button>(form, "btnTest2").Enabled);
                    Invoke(form, "SetDevelopmentLogin", "SalesManager");
                    Assert.Empty(Find<TextBox>(form, "tbPassword").Text);
                }
            });
        }

        [Fact]
        public void UnreadableShortcutStoreStillOffersSetupInsteadOfBreakingLogin()
        {
            StartupPerformanceTests.OnStaThread(() =>
            {
                using (var form = new Login(() => true,
                    role => throw new InvalidOperationException("Cannot read protected local settings."), role => { }))
                {
                    Invoke(form, "ConfigureDevelopmentShortcuts");
                    Assert.True(Find<Button>(form, "btnTest2").Enabled);
                }
            });
        }

        private static DevelopmentLogin ConfiguredLogin(string role)
        {
            var settings = new NameValueCollection
            {
                ["DemoLogin." + role + ".UserId"] = "local-demo",
                ["DemoLogin." + role + ".Password"] = "local-secret"
            };
            Assert.True(DevelopmentAccounts.TryGetLogin(settings, role, true, out var login));
            return login;
        }

        private static T Find<T>(Control form, string name) where T : Control =>
            (T)Assert.Single(form.Controls.Find(name, true));

        private static void Invoke(Login form, string name, params object[] args) =>
            typeof(Login).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, args);
    }
}
