using System;
using System.Drawing;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterLoginForm : Form
    {
        private readonly bool _setup;
        private readonly TabControl _tabs;
        private readonly TabPage _teacherTab;
        private TextBox _adminPasswordBox;
        private TextBox _adminConfirmBox;
        private Button _adminButton;
        private Label _adminErrorLabel;
        private ComboBox _usernameBox;
        private TextBox _teacherPasswordBox;
        private CheckBox _rememberBox;
        private Button _teacherButton;
        private Label _teacherErrorLabel;

        public MasterSession Session { get; private set; }

        public MasterLoginForm()
        {
            _setup = !MasterCredentials.HasPassword();

            Text = "LABSYNC Master PC";
            ClientSize = new Size(660, 520);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = MasterTheme.Canvas;
            MasterTheme.ApplyIcon(this);

            var background = new MasterGradientPanel
            {
                Dock = DockStyle.Fill,
                TopColor = Color.FromArgb(252, 251, 252),
                BottomColor = Color.FromArgb(228, 226, 232),
            };

            var card = new MasterCard
            {
                Location = new Point(30, 22),
                Size = new Size(600, 474),
                BackColor = Color.White,
                CardBorder = Color.FromArgb(226, 220, 222),
            };

            var brand = BuildBrand();
            card.Controls.Add(brand);

            _tabs = new TabControl
            {
                Location = new Point(26, 122),
                Size = new Size(548, 312),
                Font = new Font("Segoe UI", 10),
                Appearance = TabAppearance.Normal,
            };

            var adminTab = new TabPage("Administrator")
            {
                BackColor = Color.White,
                Padding = new Padding(0),
            };
            _teacherTab = new TabPage("Teacher")
            {
                BackColor = Color.White,
                Padding = new Padding(0),
            };

            BuildAdminTab(adminTab);
            BuildTeacherTab(_teacherTab);

            _tabs.TabPages.Add(adminTab);
            _tabs.TabPages.Add(_teacherTab);

            card.Controls.Add(_tabs);

            var footer = new Label
            {
                Text = "Server: " + MasterApiClient.BaseUrl,
                ForeColor = Color.FromArgb(150, 146, 152),
                AutoSize = true,
                Location = new Point(34, 448),
            };
            card.Controls.Add(footer);

            background.Controls.Add(card);
            Controls.Add(background);

            if (_setup)
            {
                _teacherTab.Enabled = false;
                _teacherErrorLabel.Text = "Set the administrator password first.";
            }
            else
            {
                LoadTeacherAccounts();
            }

            _adminPasswordBox.Focus();
        }

        private Control BuildBrand()
        {
            var brand = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(598, 112),
                BackColor = Color.White,
            };

            var logo = MasterTheme.LogoImage(68);
            if (logo != null)
            {
                brand.Controls.Add(new PictureBox
                {
                    Image = logo,
                    Location = new Point(28, 22),
                    Size = new Size(68, 68),
                    BackColor = Color.White,
                    SizeMode = PictureBoxSizeMode.Zoom,
                });
            }

            brand.Controls.Add(new Label
            {
                Text = "LABSYNC",
                ForeColor = MasterTheme.Maroon,
                Font = new Font("Segoe UI", 24, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(112, 26),
            });

            brand.Controls.Add(new Label
            {
                Text = "MASTER PC  ·  Mother station console",
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 10),
                AutoSize = true,
                Location = new Point(114, 66),
            });

            brand.Controls.Add(new Panel
            {
                Location = new Point(112, 92),
                Size = new Size(450, 1),
                BackColor = MasterTheme.Border,
            });

            return brand;
        }

        private void BuildAdminTab(TabPage page)
        {
            page.Controls.Add(new Label
            {
                Text = _setup ? "CREATE ADMINISTRATOR PASSWORD" : "ADMINISTRATOR ACCESS",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = MasterTheme.Maroon,
                AutoSize = true,
                Location = new Point(22, 18),
            });
            page.Controls.Add(new Label
            {
                Text = _setup
                    ? "Protect this Master PC with a local administrator password."
                    : "Enter the local administrator password for full console control.",
                ForeColor = MasterTheme.Muted,
                AutoSize = true,
                Location = new Point(22, 48),
            });

            page.Controls.Add(new Label
            {
                Text = _setup ? "New password" : "Administrator password",
                ForeColor = MasterTheme.Text,
                AutoSize = true,
                Location = new Point(22, 104),
            });
            _adminPasswordBox = CreateInput(130, 500);
            page.Controls.Add(_adminPasswordBox);

            var buttonY = 182;
            if (_setup)
            {
                page.Controls.Add(new Label
                {
                    Text = "Confirm password",
                    ForeColor = MasterTheme.Text,
                    AutoSize = true,
                    Location = new Point(22, 158),
                });
                _adminConfirmBox = CreateInput(184, 500);
                page.Controls.Add(_adminConfirmBox);
                buttonY = 242;
            }

            _adminButton = CreatePrimaryButton(_setup ? "Create password" : "Unlock console", 180);
            _adminButton.Location = new Point(22, buttonY);
            _adminButton.Click += (s, e) => SubmitAdmin();
            page.Controls.Add(_adminButton);

            _adminErrorLabel = new Label
            {
                Text = string.Empty,
                ForeColor = MasterTheme.Danger,
                AutoSize = false,
                Size = new Size(480, 40),
                Location = new Point(22, buttonY + 48),
            };
            page.Controls.Add(_adminErrorLabel);

            AcceptButton = _adminButton;
        }

        private void BuildTeacherTab(TabPage page)
        {
            page.Controls.Add(new Label
            {
                Text = "TEACHER SIGN IN",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = MasterTheme.Maroon,
                AutoSize = true,
                Location = new Point(22, 18),
            });
            page.Controls.Add(new Label
            {
                Text = "Sign in with your LabSync teacher account. Controls follow your active schedule.",
                ForeColor = MasterTheme.Muted,
                AutoSize = true,
                Location = new Point(22, 48),
            });

            page.Controls.Add(new Label
            {
                Text = "Teacher account",
                ForeColor = MasterTheme.Text,
                AutoSize = true,
                Location = new Point(22, 92),
            });
            _usernameBox = new ComboBox
            {
                Location = new Point(22, 116),
                Width = 500,
                DropDownStyle = ComboBoxStyle.DropDown,
                Font = new Font("Segoe UI", 11),
            };
            page.Controls.Add(_usernameBox);

            page.Controls.Add(new Label
            {
                Text = "Password",
                ForeColor = MasterTheme.Text,
                AutoSize = true,
                Location = new Point(22, 156),
            });
            _teacherPasswordBox = CreateInput(180, 500);
            _teacherPasswordBox.MaxLength = 128;
            page.Controls.Add(_teacherPasswordBox);

            _rememberBox = new CheckBox
            {
                Text = "Remember this account on this Master PC",
                AutoSize = true,
                ForeColor = MasterTheme.Text,
                Location = new Point(22, 222),
                Checked = true,
            };
            page.Controls.Add(_rememberBox);

            _teacherButton = CreatePrimaryButton("Sign in", 180);
            _teacherButton.Location = new Point(22, 254);
            _teacherButton.Click += async (s, e) => await SubmitTeacherAsync();
            page.Controls.Add(_teacherButton);

            _teacherErrorLabel = new Label
            {
                Text = string.Empty,
                ForeColor = MasterTheme.Danger,
                AutoSize = false,
                Size = new Size(500, 40),
                Location = new Point(22, 302),
            };
            page.Controls.Add(_teacherErrorLabel);
        }

        private static TextBox CreateInput(int top, int width)
        {
            return new TextBox
            {
                Location = new Point(22, top),
                Width = width,
                UseSystemPasswordChar = true,
                MaxLength = 64,
                Font = new Font("Segoe UI", 11),
                BorderStyle = BorderStyle.FixedSingle,
            };
        }

        private static Button CreatePrimaryButton(string text, int width)
        {
            var button = new Button
            {
                Text = text,
                Width = width,
                Height = 38,
                BackColor = MasterTheme.Maroon,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = MasterTheme.MaroonDark;
            return button;
        }

        private void LoadTeacherAccounts()
        {
            foreach (var account in MasterTeacherAccountStore.Load())
            {
                _usernameBox.Items.Add(account);
            }

            if (_usernameBox.Items.Count > 0)
            {
                _usernameBox.SelectedIndex = 0;
            }
        }

        private void SubmitAdmin()
        {
            var password = _adminPasswordBox.Text;

            if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
            {
                _adminErrorLabel.Text = "Enter a password of at least 4 characters.";
                return;
            }

            if (_setup)
            {
                if (password != _adminConfirmBox.Text)
                {
                    _adminErrorLabel.Text = "Passwords do not match.";
                    return;
                }

                MasterCredentials.Save(password);
                Session = MasterSession.Administrator();
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            if (!MasterCredentials.Verify(password))
            {
                _adminErrorLabel.Text = "Incorrect administrator password.";
                _adminPasswordBox.SelectAll();
                _adminPasswordBox.Focus();
                return;
            }

            Session = MasterSession.Administrator();
            DialogResult = DialogResult.OK;
            Close();
        }

        private async System.Threading.Tasks.Task SubmitTeacherAsync()
        {
            var username = (_usernameBox.Text ?? string.Empty).Trim();
            var password = _teacherPasswordBox.Text;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                _teacherErrorLabel.Text = "Enter your teacher account and password.";
                return;
            }

            SetTeacherBusy(true);
            try
            {
                var client = new MasterApiClient();
                var result = await client.LoginAsync(username, password, System.Threading.CancellationToken.None);

                if (!result.Success)
                {
                    _teacherErrorLabel.Text = result.Error;
                    _teacherPasswordBox.SelectAll();
                    _teacherPasswordBox.Focus();
                    return;
                }

                if (_rememberBox.Checked)
                {
                    MasterTeacherAccountStore.Remember(result.Username);
                }

                Session = MasterSession.Teacher(result.DisplayName, result.Username, result.Token);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _teacherErrorLabel.Text = "Sign in failed: " + ex.Message;
            }
            finally
            {
                SetTeacherBusy(false);
            }
        }

        private void SetTeacherBusy(bool busy)
        {
            _teacherButton.Enabled = !busy;
            _teacherButton.Text = busy ? "Signing in..." : "Sign in";
            _usernameBox.Enabled = !busy;
            _teacherPasswordBox.Enabled = !busy;
            _rememberBox.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }
    }
}
