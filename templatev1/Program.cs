using System;
using System.Diagnostics;
using System.Windows.Forms;
using LMCIS.controller.Utilities;
using LMCIS.System_page;
using Microsoft.Extensions.Logging;

namespace LMCIS
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            var startup = Stopwatch.StartNew();
            try
            {
                Log.MinimumLevel = Configuration.LogMinimumLevel;
                new Log();
                if (Configuration.ShowConsole && !DiagnosticsConsole.Shared.TrySetVisible(true))
                    Log.LogMessage(LogLevel.Warning, "Startup", "The logging console could not be shown. File logging continues.");
                Log.LogMessage(LogLevel.Information, "Startup", "Starting version " + Application.ProductVersion +
                    " on .NET " + Environment.Version + " (" + (Environment.Is64BitProcess ? "64 bit" : "32 bit") + ").");
                Configuration.CreateAvatarFolder();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var diagnostics = new WinFormsDiagnostics())
                using (var login = new Login())
                {
                    diagnostics.Track(login);
                    login.Shown += (sender, args) => Log.LogMessage(LogLevel.Information, "Startup",
                        "Login ready after " + startup.ElapsedMilliseconds + " ms.");
                    Application.Run(login);
                }
            }
            catch (Exception error)
            {
                Log.LogException(error, "LMCIS");
                MessageBox.Show("The application could not start. Please check the application log.",
                    "Legend Motor Company Integrated System", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Log.LogMessage(LogLevel.Information, "Application", "Application stopped after " + startup.ElapsedMilliseconds + " ms.");
            }
        }
    }
}
