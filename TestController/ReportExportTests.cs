using System;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using LMCIS.controller;
using LMCIS.Order_Management;
using Microsoft.Reporting.WinForms;
using Xunit;

namespace TestController
{
    public class ReportExportTests
    {
        [Theory]
        [InlineData("pdf", ".pdf", "%PDF-", null)]
        [InlineData("excel", ".xlsx", "PK", "xl/workbook.xml")]
        [InlineData("word", ".docx", "PK", "word/document.xml")]
        public void ExportRendersThePreviewSnapshotWithoutQueryingAgain(
            string format, string expectedExtension, string expectedSignature, string expectedArchiveEntry)
        {
            WithSta(() =>
            {
                var directory = Path.Combine(Path.GetTempPath(), "warehouse-report-" + Guid.NewGuid().ToString("N"));
                var database = new RecordingDatabase();
                try
                {
                    using (var form = new staffViewReport(new OrderAnalysisReportController(database)))
                    {
                        var viewer = form.Controls.Find("rvReport", true).Cast<ReportViewer>().Single();
                        var snapshot = SampleReport();
                        using (var definition = typeof(staffViewReport).Assembly
                            .GetManifestResourceStream("LMCIS.OrderAnalysisReport.rdlc"))
                        {
                            Assert.NotNull(definition);
                            viewer.LocalReport.LoadReportDefinition(definition);
                        }
                        viewer.LocalReport.DataSources.Add(new ReportDataSource("OrderSet", snapshot));

                        var output = form.ExportReport(format, directory);

                        Assert.Empty(database.Queries);
                        Assert.Same(snapshot, viewer.LocalReport.DataSources["OrderSet"].Value);
                        Assert.Equal(directory, Path.GetDirectoryName(output));
                        Assert.Equal(expectedExtension, Path.GetExtension(output));
                        var bytes = File.ReadAllBytes(output);
                        Assert.True(bytes.Length > 100);
                        Assert.Equal(expectedSignature,
                            Encoding.ASCII.GetString(bytes, 0, expectedSignature.Length));
                        if (expectedArchiveEntry != null)
                        {
                            using (var stream = new MemoryStream(bytes))
                            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                            {
                                Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
                                Assert.NotNull(archive.GetEntry(expectedArchiveEntry));
                            }
                        }
                    }
                }
                finally
                {
                    if (Directory.Exists(directory)) Directory.Delete(directory, true);
                }
            });
        }

        [Fact]
        public void ExportWithoutAPreviewFailsBeforeCreatingFilesOrQuerying()
        {
            WithSta(() =>
            {
                var directory = Path.Combine(Path.GetTempPath(), "warehouse-no-report-" + Guid.NewGuid().ToString("N"));
                var database = new RecordingDatabase();
                try
                {
                    using (var form = new staffViewReport(new OrderAnalysisReportController(database)))
                    {
                        var error = Assert.Throws<InvalidOperationException>(() => form.ExportReport("pdf", directory));

                        Assert.Contains("preview", error.Message.ToLowerInvariant());
                        Assert.Empty(database.Queries);
                        Assert.False(Directory.Exists(directory));
                    }
                }
                finally
                {
                    if (Directory.Exists(directory)) Directory.Delete(directory, true);
                }
            });
        }

        private static DataTable SampleReport()
        {
            var table = new DataTable("OrderSet");
            table.Columns.Add("orderID", typeof(string));
            table.Columns.Add("CustomerAccountID", typeof(string));
            table.Columns.Add("CustomerID", typeof(string));
            table.Columns.Add("CustomerName", typeof(string));
            table.Columns.Add("orderDate", typeof(DateTime));
            table.Columns.Add("OrderStatus", typeof(string));
            table.Columns.Add("orderTotal", typeof(decimal));
            table.Rows.Add("OD00000001", "CA00001", "LMC00001", "Preview snapshot customer",
                new DateTime(2026, 10, 20), "Shipped", 123.45m);
            return table;
        }

        private static void WithSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception error) { failure = error; }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Report export did not complete within 30 seconds.");
            if (failure != null) throw new Exception("Report export check failed on an STA thread.", failure);
        }
    }
}
