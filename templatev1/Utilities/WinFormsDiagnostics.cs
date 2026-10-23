using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Logging;

namespace LMCIS
{
    internal sealed class WinFormsDiagnostics : IDisposable
    {
        private readonly Action<string> notifyUser;
        private readonly Dictionary<Form, TrackedView> views = new Dictionary<Form, TrackedView>();
        private readonly Timer timer;
        private bool disposed;

        public WinFormsDiagnostics(Action<string> notifyUser = null, bool monitorForms = true)
        {
            this.notifyUser = notifyUser ?? (message => MessageBox.Show(message, "Application error",
                MessageBoxButtons.OK, MessageBoxIcon.Error));
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            if (monitorForms)
            {
                timer = new Timer { Interval = 500 };
                timer.Tick += ScanForms;
                timer.Start();
            }
        }

        public void Track(Form form)
        {
            if (disposed || form == null || form.IsDisposed || views.ContainsKey(form)) return;
            var view = new TrackedView(form);
            view.Shown = (sender, args) => RecordOpened(view);
            view.VisibilityChanged = (sender, args) =>
            {
                if (!view.Opened && form.Visible) RecordOpened(view);
                else if (view.Opened)
                    Log.LogMessage(LogLevel.Information, "Navigation", form.GetType().Name +
                        (form.Visible ? " shown." : " hidden."));
            };
            view.Closed = (sender, args) => ReleaseView(form, true);
            view.Disposed = (sender, args) => ReleaseView(form, true);
            views.Add(form, view);
            form.Shown += view.Shown;
            form.VisibleChanged += view.VisibilityChanged;
            form.FormClosed += view.Closed;
            form.Disposed += view.Disposed;
            if (form.Visible) RecordOpened(view);
        }

        private static void RecordOpened(TrackedView view)
        {
            if (view.Opened) return;
            view.Opened = true;
            view.Elapsed.Restart();
            Log.LogMessage(LogLevel.Information, "Navigation", view.Form.GetType().Name + " opened.");
        }

        private void ReleaseView(Form form, bool recordClosed)
        {
            if (!views.TryGetValue(form, out var view)) return;
            form.Shown -= view.Shown;
            form.VisibleChanged -= view.VisibilityChanged;
            form.FormClosed -= view.Closed;
            form.Disposed -= view.Disposed;
            views.Remove(form);
            view.Elapsed.Stop();
            if (recordClosed && view.Opened)
                Log.LogMessage(LogLevel.Information, "Navigation",
                    form.GetType().Name + " closed after " + view.Elapsed.ElapsedMilliseconds + " ms.");
        }

        private void ScanForms(object sender, EventArgs args)
        {
            if (disposed) return;
            foreach (var form in Application.OpenForms.Cast<Form>().ToArray()) Track(form);
        }

        internal void HandleUiException(Exception error)
        {
            if (disposed) return;
            Log.LogException(error, "WinForms UI");
            notifyUser("The action could not finish. Review the application log at " + Log.CurrentLogFilePath + ", then try again.");
        }

        private void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs args) =>
            HandleUiException(args.Exception);

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs args) =>
            Log.LogException(args.ExceptionObject as Exception, "Unhandled application error");

        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args) =>
            Log.LogException(args.Exception, "Background task");

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer?.Stop();
            timer?.Dispose();
            Application.ThreadException -= OnThreadException;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
            foreach (var form in views.Keys.ToArray()) ReleaseView(form, false);
        }

        private sealed class TrackedView
        {
            internal TrackedView(Form form) { Form = form; }
            internal readonly Form Form;
            internal readonly Stopwatch Elapsed = new Stopwatch();
            internal bool Opened;
            internal EventHandler Shown;
            internal EventHandler VisibilityChanged;
            internal FormClosedEventHandler Closed;
            internal EventHandler Disposed;
        }
    }
}
