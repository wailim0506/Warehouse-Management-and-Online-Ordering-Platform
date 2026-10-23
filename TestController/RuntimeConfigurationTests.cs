using System;
using System.Collections.Specialized;
using LMCIS.controller.Utilities;
using Xunit;

namespace TestController
{
    public class RuntimeConfigurationTests
    {
        [Fact]
        public void ExplicitConnectionEnvironmentValueIsTheOnlyCandidate()
        {
            var settings = Settings(
                "ConnectionString1", "legacy-one",
                "ConnectionString2", "legacy-two");

            var candidates = Configuration.GetDataBaseConnectionStringsList(settings,
                name => name == "WAREHOUSE_CONNECTION_STRING" ? " env-connection " : null);

            Assert.Equal(new[] { "env-connection" }, candidates);
        }

        [Fact]
        public void MissingConnectionEnvironmentValuePreservesLegacyCandidateOrder()
        {
            var settings = Settings(
                "ConnectionString2", "legacy-two",
                "ConnectionString1", "legacy-one",
                "ConnectionString3", " ");

            var candidates = Configuration.GetDataBaseConnectionStringsList(settings, _ => null);

            Assert.Equal(new[] { "legacy-two", "legacy-one" }, candidates);
        }

        [Fact]
        public void GoogleMapsKeyEnvironmentOverridesAppSettingAndBlankEnvironmentFallsBack()
        {
            var settings = Settings("GoogleMapsApiKey", "local-key");

            Assert.Equal("env-key", Configuration.GetGoogleMapsApiKey(settings,
                name => name == "WAREHOUSE_GOOGLE_MAPS_API_KEY" ? " env-key " : null));
            Assert.Equal("local-key", Configuration.GetGoogleMapsApiKey(settings,
                name => name == "WAREHOUSE_GOOGLE_MAPS_API_KEY" ? " " : null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Your_API_key")]
        [InlineData("YOUR_API_KEY_HERE")]
        public void MissingOrPlaceholderGoogleMapsKeyFailsClearly(string key)
        {
            var settings = Settings("GoogleMapsApiKey", key);

            var error = Assert.Throws<InvalidOperationException>(() =>
                Configuration.GetGoogleMapsApiKey(settings, _ => null));

            Assert.Contains("Google Maps", error.Message);
        }

        [Fact]
        public void DevModeEnvironmentOverridesAppSettingAndInvalidValueFailsClosed()
        {
            var enabledInSettings = Settings("DevMode", "true");

            Assert.False(Configuration.GetDevMode(enabledInSettings,
                name => name == "WAREHOUSE_DEV_MODE" ? "not-a-bool" : null));
            Assert.False(Configuration.GetDevMode(enabledInSettings,
                name => name == "WAREHOUSE_DEV_MODE" ? "false" : null));
            Assert.True(Configuration.GetDevMode(enabledInSettings, _ => null));
        }

        [Fact]
        public void UploadDirectoryUsesEnvironmentThenSettingThenCurrentDirectoryAndResolvesRelativePaths()
        {
            var settings = Settings("UploadDirectory", "local-uploads");

            Assert.Equal(@"C:\warehouse\env-uploads", Configuration.GetUploadDirectory(settings,
                name => name == "WAREHOUSE_UPLOAD_DIRECTORY" ? "env-uploads" : null,
                @"C:\warehouse"));
            Assert.Equal(@"C:\warehouse\local-uploads", Configuration.GetUploadDirectory(settings,
                _ => null, @"C:\warehouse"));
            Assert.Equal(@"C:\warehouse\Upload", Configuration.GetUploadDirectory(new NameValueCollection(),
                _ => null, @"C:\warehouse"));
        }

        private static NameValueCollection Settings(params string[] keyValues)
        {
            var settings = new NameValueCollection();
            for (var index = 0; index < keyValues.Length; index += 2)
                settings.Add(keyValues[index], keyValues[index + 1]);
            return settings;
        }
    }
}
