using System;
using System.Drawing;
using System.Windows.Forms;

namespace LMCIS
{
    internal static class WindowLayout
    {
        internal static void SizeRows(DataGridView grid)
        {
            // Reserve room for the scaled row font, cell borders and vertical padding.
            var font = grid.RowsDefaultCellStyle.Font ?? grid.Font;
            grid.RowTemplate.Height = Math.Max(grid.RowTemplate.Height,
                TextRenderer.MeasureText("Ag", font).Height + 10);
        }

        // Keep the destination's designed surface when a navigation shrinks its window.
        private static void PreserveExtent(Form form)
        {
            var client = form.ClientSize;
            var minimum = form.AutoScrollMinSize;
            form.AutoScroll = true;
            form.AutoScrollMinSize = new Size(
                Math.Max(minimum.Width, client.Width),
                Math.Max(minimum.Height, client.Height));
        }

        internal static void SetNavigationBounds(Form source, Form destination)
        {
            if (source.Width < destination.Width || source.Height < destination.Height)
                PreserveExtent(destination);

            destination.StartPosition = FormStartPosition.Manual;
            destination.Location = source.Location;
            destination.Size = source.Size;
        }

        // WinForms scales each designer surface for its font before Load. Preserve that
        // extent for scrolling, then fit the outer window to the current monitor.
        internal static void FitToWorkArea(Form form)
        {
            if (form.WindowState != FormWindowState.Normal) return;

            var area = Screen.FromControl(form).WorkingArea;
            int width = Math.Min(form.Width, area.Width);
            int height = Math.Min(form.Height, area.Height);
            if (width < form.Width || height < form.Height)
                PreserveExtent(form);
            int left = Math.Max(area.Left, Math.Min(form.Left, area.Right - width));
            int top = Math.Max(area.Top, Math.Min(form.Top, area.Bottom - height));
            form.SetBounds(left, top, width, height);
        }
    }
}
