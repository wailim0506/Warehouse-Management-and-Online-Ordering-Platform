using System;
using System.Drawing;
using System.Windows.Forms;

namespace LMCIS.Order_Management
{
    internal static class OrderRowLayout
    {
        internal static void Position(Panel panel, int rowIndex, Control[] headers, Control[] cells, Button action)
        {
            // Headers are on the form; rows are inside the panel in the order group.
            // Use their scaled bounds rather than the designer's original coordinates.
            int panelLeft = panel.Parent.Left + panel.Left;
            int headerHeight = headers[0].Height;
            int cellHeight = Math.Max(headerHeight, TextRenderer.MeasureText("Ag", cells[0].Font).Height);
            Size preferred = action.GetPreferredSize(Size.Empty);
            Size text = TextRenderer.MeasureText(action.Text, action.Font);
            int buttonWidth = Math.Max(preferred.Width, text.Width + Math.Max(12, headerHeight));
            int buttonHeight = Math.Max(preferred.Height, Math.Max(cellHeight, text.Height + 6));
            int rowHeight = Math.Max((headerHeight * 50 + 9) / 18,
                Math.Max(cellHeight, buttonHeight) + Math.Max(8, headerHeight / 2));
            int center = rowIndex * rowHeight + rowHeight / 2;

            for (int i = 0; i < headers.Length; i++)
                cells[i].Bounds = new Rectangle(headers[i].Left - panelLeft, center - cellHeight / 2,
                    headers[i].Width, cellHeight);

            int gap = Math.Max(4, headerHeight / 2);
            action.Bounds = new Rectangle(cells[cells.Length - 1].Right + gap, center - buttonHeight / 2,
                buttonWidth, buttonHeight);
        }
    }
}
