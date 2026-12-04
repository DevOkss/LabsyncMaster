using System;
using System.Drawing;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterChangePasswordForm : Form
    {
        private readonly TextBox _currentBox;
        private readonly TextBox _newBox;
        private readonly TextBox _confirmBox;

        public string NewPassword => _newBox.Text;

        public MasterChangePasswordForm()
        {
            Text = "Change Administrator Password";
            Icon = SystemIcons.Application;
            ClientSize = new Size(460, 320);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var title = new Label
            {
                Text = "CHANGE ADMINISTRATOR PASSWORD",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 0, 0),
                AutoSize = true,
                Location = new Point(20, 14),
            };
            var subtitle = new Label
            {
                Text = "The password protects full console access on this Master PC.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 46),
            };

            var currentLabel = new Label { Text = "Current password", AutoSize = true, Location = new Point(22, 86) };
            _currentBox = CreatePasswordBox(110);

            var newLabel = new Label { Text = "New password", AutoSize = true, Location = new Point(22, 146) };
            _newBox = CreatePasswordBox(170);

            var confirmLabel = new Label { Text = "Confirm new password", AutoSize = true, Location = new Point(22, 206) };
            _confirmBox = CreatePasswordBox(230);

            var ok = new Button
            {
                Text = "Change",
                Width = 110,
                Height = 34,
                Location = new Point(218, 274),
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
                Location = new Point(338, 274),
                DialogResult = DialogResult.Cancel,
            };

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(currentLabel);
            Controls.Add(_currentBox);
            Controls.Add(newLabel);
            Controls.Add(_newBox);
            Controls.Add(confirmLabel);
            Controls.Add(_confirmBox);
            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            _currentBox.Focus();
        }

        private static TextBox CreatePasswordBox(int top)
        {
            return new TextBox
            {
                Location = new Point(22, top),
                Width = 416,
                UseSystemPasswordChar = true,
                MaxLength = 64,
                Font = new Font("Consolas", 12),
            };
        }

        private void Submit()
        {
            if (!MasterCredentials.Verify(_currentBox.Text))
            {
                MessageBox.Show(this, "The current administrator password is incorrect.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _currentBox.SelectAll();
                _currentBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(_newBox.Text) || _newBox.Text.Length < 4)
            {
                MessageBox.Show(this, "Enter a new password of at least 4 characters.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _newBox.SelectAll();
                _newBox.Focus();
                return;
            }

            if (_newBox.Text != _confirmBox.Text)
            {
                MessageBox.Show(this, "The new passwords do not match.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _confirmBox.SelectAll();
                _confirmBox.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
