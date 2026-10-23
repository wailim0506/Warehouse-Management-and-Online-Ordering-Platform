using System;
using System.Windows.Forms;
using LMCIS.controller;
using LMCIS.controller.Utilities;

namespace LMCIS
{
    public partial class DevTool : Form
    {
        public DevTool()
        {
            InitializeComponent();
        }

        private void test_Database_and_Controller_Load(object sender, EventArgs e)
        {
            if (!Configuration.IsDevMode())
            {
                MessageBox.Show("Developer tools are available only in development mode.");
                Close();
                return;
            }

            button1.Enabled = false;
            button1.Visible = false;
        }

        private void btnTest1_Click_1(object sender, EventArgs e)
        {
            string password = tbHashPassword.Text;
            string hashedPassword = DevTools.HashPassword(password);
            Clipboard.SetText(hashedPassword);
            MessageBox.Show("Password hashed successfully and Copied to clipboard.");
        }

        private void button1_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Use the account ID and new password fields to update one account.");
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (!Configuration.IsDevMode())
            {
                MessageBox.Show("Password changes are available only in development mode.");
                return;
            }

            string userId = textBox3.Text.Trim();
            string newPassword = textBox1.Text;
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(newPassword))
            {
                MessageBox.Show("Enter both an account ID and a new password.");
                return;
            }

            using (var devTools = new DevTools())
            {
                MessageBox.Show(devTools.DeveloperToolForgetPassword(userId, newPassword)
                    ? "Password updated successfully."
                    : "Password not updated. Check the account ID and try again.");
            }
        }
    }
}
