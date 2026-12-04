using System;
using System.Drawing;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterSettingsForm : Form
    {
        private readonly MasterSettings _settings;
        private NumericUpDown _portBox;
        private TextBox _secretBox;
        private Label _firewallLabel;
        private Label _ipLabel;

        public MasterSettings Settings { get; private set; }

        public MasterSettingsForm(MasterSettings settings)
        {
            _settings = settings ?? new MasterSettings();
            _settings.Normalize();

            Text = "Master PC Network";
            Icon = SystemIcons.Application;
            ClientSize = new Size(590, 360);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            BuildUi();
            LoadSettings();
        }

        private void BuildUi()
        {
            var title = new Label
            {
                Text = "MASTER PC NETWORK",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 0, 0),
                AutoSize = true,
                Location = new Point(20, 14),
            };
            var subtitle = new Label
            {
                Text = "Client agents connect to this PC over the trusted LAN.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 46),
            };

            var portLabel = new Label { Text = "TCP port", AutoSize = true, Location = new Point(22, 84) };
            _portBox = new NumericUpDown
            {
                Location = new Point(160, 80),
                Width = 100,
                Minimum = 1,
                Maximum = 65535,
            };
            _portBox.ValueChanged += (s, e) => UpdateFirewallStatus();

            _ipLabel = new Label
            {
                Text = string.Empty,
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(280, 84),
            };

            var secretLabel = new Label { Text = "Shared secret", AutoSize = true, Location = new Point(22, 122) };
            _secretBox = new TextBox
            {
                Location = new Point(160, 118),
                Width = 300,
                MaxLength = 256,
                Font = new Font("Consolas", 9),
            };
            var generate = new Button
            {
                Text = "Generate",
                Location = new Point(468, 116),
                Width = 82,
                Height = 27,
            };
            generate.Click += (s, e) => GenerateSecret();
            var copy = new Button
            {
                Text = "Copy",
                Location = new Point(160, 150),
                Width = 82,
                Height = 27,
            };
            copy.Click += (s, e) => CopySecret();

            var firewallButton = new Button
            {
                Text = "Open Firewall Port",
                Location = new Point(160, 194),
                Width = 150,
                Height = 30,
            };
            firewallButton.Click += (s, e) => OpenFirewall();
            _firewallLabel = new Label
            {
                Text = "Firewall status not checked.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(322, 200),
            };

            var note = new Label
            {
                Text = "The secret is protected with Windows DPAPI for this Windows user.\r\n" +
                       "Use the same secret on every client PC. Keep it private.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 240),
            };

            var save = new Button
            {
                Text = "Save",
                Width = 110,
                Height = 34,
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(328, 306),
            };
            save.FlatAppearance.BorderSize = 0;
            save.Click += (s, e) => SaveAndClose();

            var cancel = new Button
            {
                Text = "Cancel",
                Width = 110,
                Height = 34,
                DialogResult = DialogResult.Cancel,
                Location = new Point(448, 306),
            };

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(portLabel);
            Controls.Add(_portBox);
            Controls.Add(_ipLabel);
            Controls.Add(secretLabel);
            Controls.Add(_secretBox);
            Controls.Add(generate);
            Controls.Add(copy);
            Controls.Add(firewallButton);
            Controls.Add(_firewallLabel);
            Controls.Add(note);
            Controls.Add(save);
            Controls.Add(cancel);

            AcceptButton = save;
            CancelButton = cancel;
        }

        private void LoadSettings()
        {
            _portBox.Value = Math.Max(_portBox.Minimum, Math.Min(_portBox.Maximum, _settings.Port));
            _secretBox.Text = _settings.Secret;

            var addresses = LanNetwork.GetLocalIPv4Addresses();
            _ipLabel.Text = addresses.Count == 0
                ? "No LAN IPv4 address found."
                : "This Master PC: " + string.Join(", ", addresses);
            UpdateFirewallStatus();
        }

        private void UpdateFirewallStatus()
        {
            var port = (int)_portBox.Value;
            var present = LanFirewall.IsRulePresent(port);
            _firewallLabel.Text = present
                ? "Firewall rule present."
                : "Rule not found. Clients may be blocked.";
            _firewallLabel.ForeColor = present
                ? Color.FromArgb(46, 160, 67)
                : Color.FromArgb(200, 40, 40);
        }

        private void GenerateSecret()
        {
            if (!string.IsNullOrWhiteSpace(_secretBox.Text)
                && MessageBox.Show(this,
                    "Generating a new secret will disconnect all configured clients until they use the new secret.\r\n\r\nContinue?",
                    "Master PC Network", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            _secretBox.Text = MasterSettingsStore.GenerateSecret();
        }

        private void CopySecret()
        {
            if (string.IsNullOrWhiteSpace(_secretBox.Text))
            {
                return;
            }

            try
            {
                Clipboard.SetText(_secretBox.Text);
                _firewallLabel.Text = "Secret copied to clipboard.";
                _firewallLabel.ForeColor = Color.FromArgb(46, 160, 67);
            }
            catch
            {
                MessageBox.Show(this, "Could not copy the secret.", "Master PC Network",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenFirewall()
        {
            var port = (int)_portBox.Value;
            var ok = LanFirewall.EnsureRule(port);
            _firewallLabel.Text = ok
                ? "Firewall rule present."
                : "Firewall rule was not added (UAC may have been cancelled).";
            _firewallLabel.ForeColor = ok ? Color.FromArgb(46, 160, 67) : Color.FromArgb(200, 40, 40);
        }

        private void SaveAndClose()
        {
            var settings = new MasterSettings
            {
                Port = (int)_portBox.Value,
                Secret = _secretBox.Text.Trim(),
            };
            settings.Normalize();

            if (!MasterSettingsStore.TryReadSecret(settings.Secret, out _))
            {
                MessageBox.Show(this,
                    "Enter a shared secret (Base64, at least 16 bytes) or click Generate.",
                    "Master PC Network", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!LanFirewall.IsRulePresent(settings.Port))
            {
                var choice = MessageBox.Show(this,
                    "The Windows Firewall rule for this port was not found.\r\n\r\nOpen it now? (requires administrator approval)",
                    "Master PC Network", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (choice == DialogResult.Yes && !LanFirewall.EnsureRule(settings.Port))
                {
                    MessageBox.Show(this,
                        "The firewall rule was not added. Client PCs may not be able to connect.",
                        "Master PC Network", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            Settings = settings;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
