using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterTeacherAccountsForm : Form
    {
        private readonly ListBox _listBox;

        public MasterTeacherAccountsForm()
        {
            Text = "Teacher Accounts";
            Icon = SystemIcons.Application;
            ClientSize = new Size(460, 360);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var title = new Label
            {
                Text = "TEACHER ACCOUNTS",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 0, 0),
                AutoSize = true,
                Location = new Point(20, 14),
            };
            var subtitle = new Label
            {
                Text = "Teacher accounts live in the LabSync server. This list shows the usernames\r\n" +
                       "remembered on this Master PC for quick sign-in. Passwords are never stored.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 46),
            };

            _listBox = new ListBox
            {
                Location = new Point(22, 108),
                Width = 416,
                Height = 150,
                Font = new Font("Segoe UI", 11),
            };
            _listBox.SelectedIndexChanged += (s, e) => RefreshButtons();

            var remove = new Button
            {
                Text = "Forget Account",
                Width = 130,
                Height = 32,
                Location = new Point(22, 272),
                Enabled = false,
            };
            remove.Click += (s, e) => ForgetSelected();

            var clear = new Button
            {
                Text = "Forget All",
                Width = 130,
                Height = 32,
                Location = new Point(162, 272),
                Enabled = false,
            };
            clear.Click += (s, e) => ForgetAll();

            var close = new Button
            {
                Text = "Close",
                Width = 110,
                Height = 34,
                Location = new Point(328, 272),
                DialogResult = DialogResult.Cancel,
            };

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(_listBox);
            Controls.Add(remove);
            Controls.Add(clear);
            Controls.Add(close);

            AcceptButton = close;
            CancelButton = close;

            LoadAccounts();
        }

        private void LoadAccounts()
        {
            _listBox.Items.Clear();
            foreach (var account in MasterTeacherAccountStore.Load())
            {
                _listBox.Items.Add(account);
            }
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            var hasSelection = _listBox.SelectedItem != null;
            foreach (Control control in Controls)
            {
                if (control is Button button
                    && (button.Text == "Forget Account" || button.Text == "Forget All"))
                {
                    button.Enabled = hasSelection || button.Text == "Forget All" && _listBox.Items.Count > 0;
                }
            }
        }

        private void ForgetSelected()
        {
            var selected = Convert.ToString(_listBox.SelectedItem);
            if (string.IsNullOrWhiteSpace(selected))
            {
                return;
            }

            if (MessageBox.Show(this,
                    "Remove \"" + selected + "\" from the remembered accounts on this Master PC?",
                    "Teacher Accounts", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            MasterTeacherAccountStore.Forget(selected);
            LoadAccounts();
        }

        private void ForgetAll()
        {
            if (_listBox.Items.Count == 0)
            {
                return;
            }

            if (MessageBox.Show(this,
                    "Remove all remembered teacher accounts from this Master PC?",
                    "Teacher Accounts", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            MasterTeacherAccountStore.Clear();
            LoadAccounts();
        }
    }
}
