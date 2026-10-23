using System;
using System.IO;
using Warehouse.Tools;
using Xunit;

namespace TestController
{
    public class DemoToolTests
    {
        [Fact]
        public void HelpDoesNotRequireConfiguration()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = DemoTool.Run(new[] { "--help" }, output, error, _ => null);

            Assert.Equal(0, exitCode);
            Assert.Contains("preview-demo", output.ToString());
            Assert.Contains("seed-demo", output.ToString());
            Assert.Empty(error.ToString());
        }

        [Fact]
        public void PreviewShowsSyntheticRowsAndRolesWithoutDatabaseConfiguration()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = DemoTool.Run(new[] { "preview-demo" }, output, error, _ => null);

            Assert.Equal(0, exitCode);
            Assert.Contains("LMC00001", output.ToString());
            Assert.Contains("Customer", output.ToString());
            Assert.Empty(error.ToString());
        }

        [Fact]
        public void InvalidArgumentsReturnUsageError()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = DemoTool.Run(new[] { "seed-demo", "--password", "sensitive-value" },
                output, error, _ => null);

            Assert.Equal(2, exitCode);
            Assert.DoesNotContain("sensitive-value", output.ToString() + error.ToString());
        }

        [Fact]
        public void MissingSeedConfigurationIsReportedWithoutSecretValues()
        {
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = DemoTool.Run(new[] { "seed-demo" }, output, error, _ => null);

            Assert.NotEqual(0, exitCode);
            Assert.Contains("WAREHOUSE_SEED_CONNECTION_STRING", error.ToString());
            Assert.Contains("WAREHOUSE_DEMO_PASSWORD", error.ToString());
        }

        [Fact]
        public void InvalidDatabaseNameReturnsUsageErrorBeforeReadingEnvironment()
        {
            var output = new StringWriter();
            var error = new StringWriter();
            var environmentReads = 0;

            var exitCode = DemoTool.Run(new[] { "seed-demo", "--database", "production" }, output, error,
                _ => { environmentReads++; return null; });

            Assert.Equal(2, exitCode);
            Assert.Equal(0, environmentReads);
            Assert.Contains("database", error.ToString().ToLowerInvariant());
        }

        [Fact]
        public void FailedSeedNeverPrintsSecretValues()
        {
            var output = new StringWriter();
            var error = new StringWriter();
            const string connectionSecret = "not a connection string;password=secret-value";
            const string demoPassword = "demo-password-secret";

            var exitCode = DemoTool.Run(new[] { "seed-demo" }, output, error,
                name => name == "WAREHOUSE_SEED_CONNECTION_STRING" ? connectionSecret :
                        name == "WAREHOUSE_DEMO_PASSWORD" ? demoPassword : null);

            Assert.NotEqual(0, exitCode);
            Assert.DoesNotContain(connectionSecret, output.ToString() + error.ToString());
            Assert.DoesNotContain(demoPassword, output.ToString() + error.ToString());
        }

        [Fact]
        public void InvalidServerConnectionStringDoesNotClaimPasswordOrDatabaseIsInvalid()
        {
            var output = new StringWriter();
            var error = new StringWriter();
            const string connectionSecret = "not a connection string;password=secret-value";
            const string demoPassword = "demo-password-secret";

            var exitCode = DemoTool.Run(new[] { "seed-demo" }, output, error,
                name => name == "WAREHOUSE_SEED_CONNECTION_STRING" ? connectionSecret :
                        name == "WAREHOUSE_DEMO_PASSWORD" ? demoPassword : null);

            Assert.NotEqual(0, exitCode);
            Assert.Contains("connection", error.ToString().ToLowerInvariant());
            Assert.DoesNotContain("password is invalid", error.ToString().ToLowerInvariant());
            Assert.DoesNotContain(connectionSecret, output.ToString() + error.ToString());
            Assert.DoesNotContain(demoPassword, output.ToString() + error.ToString());
        }
    }
}
