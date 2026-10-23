namespace LMCIS
{
    partial class DevTool
    {
        private System.ComponentModel.IContainer components;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refreshTimer?.Stop();
                components?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            SuspendLayout();
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(940, 650);
            MinimumSize = new System.Drawing.Size(760, 520);
            Font = new System.Drawing.Font("Segoe UI", 10F);
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Name = "DevTool";
            Text = "Developer and Test Tools";
            ResumeLayout(false);
        }
    }
}
