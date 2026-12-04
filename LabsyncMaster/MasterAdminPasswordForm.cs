using System;
using System.Drawing;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterAdminPasswordForm : Form
    {
        private readonly TextBox _passwordBox;
        private readonly TextBox _confirmBox;

        public string Password => _passwordBox.Text;

        public MasterAdminPasswordForm()
        {
            Text = "Sync Admin Password";
            Icon = SystemIcons.Application;
            ClientSize = new Size(440, 220);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var label = new Label
            {
                Text = "Enter the admin password to send to all client PCs:",
                AutoSize = true,
                Location = new Point(20, 18),
            };
            var passwordLabel = new Label
            {
                Text = "Password",
                AutoSize = true,
                Location = new Point(22, 52),
            };
            _passwordBox = new TextBox
            {
                Location = new Point(22, 76),
                Width = 396,
                UseSystemPasswordChar = true,
                MaxLength = 64,
                Font = new Font("Consolas", 12),
            };
            var confirmLabel = new Label
            {
                Text = "Confirm password",
                AutoSize = true,
                Location = new Point(22, 108),
            };
            _confirmBox = new TextBox
            {
                Location = new Point(22, 132),
                Width = 396,
                UseSystemPasswordChar = true,
                MaxLength = 64,
                Font = new Font("Consolas", 12),
            };

            var ok = new Button
            {
                Text = "Send",
                Width = 110,
                Height = 34,
                Location = new Point(198, 174),
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
            };
            ok.FlatAppearance.BorderSize = 0;
            ok.Click += (s, e) => Submit();

            var cancel = new Button
            {
                Text = "Cancel",
                Width = 110,
                Height = 34,
                Location = new Point(318, 174),
                DialogResult = DialogResult.Cancel,
            };

            Controls.Add(label);
            Controls.Add(passwordLabel);
            Controls.Add(_passwordBox);
            Controls.Add(confirmLabel);
            Controls.Add(_confirmBox);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            _passwordBox.Focus();
        }

        private void Submit()
        {
            var password = _passwordBox.Text;
            if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
            {
                MessageBox.Show(this, "Enter a password of at least 4 characters.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (password != _confirmBox.Text)
            {
                MessageBox.Show(this, "Passwords do not match.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
