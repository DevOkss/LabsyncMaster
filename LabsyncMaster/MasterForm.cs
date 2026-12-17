using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using labsync_lan;

namespace LabsyncMaster
{
    public class MasterForm : Form
    {
        private readonly MasterSession _session;
        private readonly MasterApiClient _api = new MasterApiClient();
        private LanHostServer _server;
        private MasterSettings _settings;
        private TeacherContext _context = new TeacherContext();
        private List<LanClientInfo> _visibleClients = new List<LanClientInfo>();
        private DataGridView _grid;
        private TextBox _logBox;
        private Label _statusLabel;
        private Label _scopeLabel;
        private Label _roleLabel;
        private Label _versionLabel;
        private Button _lockButton;
        private Button _unlockButton;
        private Button _restartButton;
        private Button _shutdownButton;
        private Button _infoButton;
        private Button _shareButton;
        private Button _wallButton;
        private Button _syncButton;
        private Button _settingsButton;
        private Button _switchButton;
        private Button _passwordButton;
        private Button _accountsButton;
        private Button _updateButton;
        private ContextMenuStrip _clientMenu;
        private ToolStripLabel _menuHeader;
        private ToolStripMenuItem _menuLockButton;
        private ToolStripMenuItem _menuUnlockButton;
        private ToolStripMenuItem _menuRestartButton;
        private ToolStripMenuItem _menuShutdownButton;
        private ToolStripMenuItem _menuInfoButton;
        private ToolStripMenuItem _menuViewScreenButton;
        private ToolStripMenuItem _menuSendFileButton;
        private readonly Dictionary<string, MasterScreenViewerForm> _viewers =
            new Dictionary<string, MasterScreenViewerForm>(StringComparer.OrdinalIgnoreCase);
        private MasterScreenWallForm _wallForm;
        private System.Windows.Forms.Timer _contextTimer;
        private bool _busy;
        private bool _refreshingContext;
        private bool _contextReady;
        private bool _signingOut;
        private bool _checkingUpdates;

        public bool SignOutRequested { get; private set; }

        public MasterForm(MasterSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));

            Text = "LABSYNC Master PC";
            ClientSize = new Size(1180, 740);
            MinimumSize = new Size(1060, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);
            BackColor = MasterTheme.Canvas;
            MasterTheme.ApplyIcon(this);
            FormClosed += (s, e) => StopHost();

            BuildUi();
            ApplyRoleUi();
            Shown += async (s, e) => await InitializeAsync();
        }

        private void BuildUi()
        {
            var gridCard = new MasterCard
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(1),
                BackColor = Color.White,
                CardBorder = MasterTheme.Border,
            };

            var gridHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.White,
            };
            gridHeader.Controls.Add(new Label
            {
                Text = "CONNECTED CLIENT PCs",
                ForeColor = MasterTheme.Maroon,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(14, 12),
            });
            gridHeader.Controls.Add(new Label
            {
                Text = "Right-click a PC to view its screen, send a file, or send a command",
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 9),
                Dock = DockStyle.Right,
                Width = 430,
                TextAlign = ContentAlignment.MiddleRight,
            });
            gridHeader.Controls.Add(new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = MasterTheme.Border,
            });

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                GridColor = Color.FromArgb(235, 235, 238),
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                Font = new Font("Segoe UI", 9.5f),
                RowTemplate = { Height = 30 },
            };
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(250, 248, 248);
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = MasterTheme.Maroon;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(250, 248, 248);
            _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = MasterTheme.Maroon;
            _grid.ColumnHeadersHeight = 34;
            _grid.DefaultCellStyle.SelectionBackColor = MasterTheme.MaroonSoft;
            _grid.DefaultCellStyle.SelectionForeColor = MasterTheme.Text;
            _grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);

            AddColumn("PC", 130);
            AddColumn("Hostname", 120);
            AddColumn("Lab", 70);
            AddColumn("Unit", 55);
            AddColumn("Agent", 90);
            AddColumn("Lock", 80);
            AddColumn("Version", 75);
            AddColumn("Last seen", 90);

            _clientMenu = BuildClientMenu();
            _grid.ContextMenuStrip = _clientMenu;
            _grid.CellMouseDown += Grid_CellMouseDown;

            gridCard.Controls.Add(_grid);
            gridCard.Controls.Add(gridHeader);

            var logPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 176,
                Padding = new Padding(16, 26, 16, 14),
                BackColor = MasterTheme.Canvas,
            };
            var logLabel = new Label
            {
                Text = "COMMAND LOG",
                AutoSize = true,
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Location = new Point(18, 4),
            };
            _logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9),
                BackColor = Color.FromArgb(28, 28, 32),
                ForeColor = Color.FromArgb(224, 224, 228),
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
            };
            logPanel.Controls.Add(_logBox);
            logPanel.Controls.Add(logLabel);
            logLabel.BringToFront();

            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 92,
                BackColor = Color.White,
            };

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                Padding = new Padding(8, 10, 8, 0),
                WrapContents = false,
                BackColor = Color.White,
            };

            _lockButton = CreatePrimaryButton("Lock All", 92);
            _lockButton.Click += async (s, e) => await RunBulkAsync("lock", false);
            _unlockButton = CreatePrimaryButton("Unlock All", 104);
            _unlockButton.Click += async (s, e) => await RunBulkAsync("unlock", false);
            _restartButton = CreateSecondaryButton("Restart All", 86);
            _restartButton.Click += async (s, e) => await RunBulkAsync("restart", true);
            _shutdownButton = CreateSecondaryButton("Shutdown All", 96);
            _shutdownButton.Click += async (s, e) => await RunBulkAsync("shutdown", true);
            _infoButton = CreateSecondaryButton("Get Info", 74);
            _infoButton.Click += async (s, e) => await RunBulkAsync("info", false);
            _shareButton = CreateSecondaryButton("Share File to All", 144);
            _shareButton.Click += async (s, e) => await ShareFileAsync(true);
            _wallButton = CreateSecondaryButton("Live Monitor", 100);
            _wallButton.Click += async (s, e) => await OpenLiveMonitorAsync();
            _syncButton = CreateSecondaryButton("Sync Admin Password", 152);
            _syncButton.Click += async (s, e) => await SyncAdminPasswordAsync();
            _settingsButton = CreateSecondaryButton("Network Settings", 126);
            _settingsButton.Click += (s, e) => OpenSettings();

            actions.Controls.Add(_lockButton);
            actions.Controls.Add(_unlockButton);
            actions.Controls.Add(_restartButton);
            actions.Controls.Add(_shutdownButton);
            actions.Controls.Add(_infoButton);
            actions.Controls.Add(_shareButton);
            actions.Controls.Add(_wallButton);
            actions.Controls.Add(_syncButton);
            actions.Controls.Add(_settingsButton);

            _statusLabel = new Label
            {
                AutoSize = false,
                ForeColor = MasterTheme.Muted,
                Location = new Point(20, 64),
                Size = new Size(560, 24),
                Text = "Starting...",
            };
            _scopeLabel = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = MasterTheme.Maroon,
                Location = new Point(620, 64),
                Size = new Size(544, 24),
                Text = "Scope: all connected clients",
            };
            toolbar.Controls.Add(actions);
            toolbar.Controls.Add(_statusLabel);
            toolbar.Controls.Add(_scopeLabel);
            toolbar.Controls.Add(new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = MasterTheme.Border,
            });

            var header = new MasterGradientPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                TopColor = MasterTheme.Maroon,
                BottomColor = MasterTheme.MaroonDark,
            };

            var logo = MasterTheme.LogoImage(52);
            if (logo != null)
            {
                header.Controls.Add(new PictureBox
                {
                    Image = logo,
                    Location = new Point(22, 22),
                    Size = new Size(52, 52),
                    BackColor = Color.FromArgb(128, 0, 0),
                    SizeMode = PictureBoxSizeMode.Zoom,
                });
            }

            var title = new Label
            {
                Text = "LABSYNC MASTER",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 19, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(92, 18),
            };
            var subtitle = new Label
            {
                Text = "Mother station console  ·  manage connected lab PCs",
                ForeColor = Color.FromArgb(235, 210, 210),
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(94, 53),
            };
            _versionLabel = new Label
            {
                Text = "v" + MasterConfig.Version,
                ForeColor = Color.FromArgb(226, 190, 190),
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                Location = new Point(94, 72),
            };

            var accountPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 620,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(0, 12, 18, 0),
                BackColor = Color.FromArgb(128, 0, 0),
            };
            _roleLabel = new Label
            {
                AutoSize = false,
                Size = new Size(594, 24),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(240, 225, 225),
                Font = new Font("Segoe UI", 9.5f),
            };
            var buttonRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Width = 596,
                Height = 32,
                Margin = new Padding(0),
                Padding = new Padding(0),
                WrapContents = false,
            };
            _switchButton = CreateHeaderButton("Switch account", 126);
            _switchButton.Click += async (s, e) => await SwitchAccountAsync();
            _passwordButton = CreateHeaderButton("Change Password", 140);
            _passwordButton.Click += (s, e) => ChangeAdminPassword();
            _accountsButton = CreateHeaderButton("Teacher Accounts", 140);
            _accountsButton.Click += (s, e) => OpenTeacherAccounts();
            _updateButton = CreateHeaderButton("Check for Updates", 148);
            _updateButton.Click += async (s, e) => await CheckForUpdatesAsync(false);
            buttonRow.Controls.Add(_switchButton);
            buttonRow.Controls.Add(_passwordButton);
            buttonRow.Controls.Add(_accountsButton);
            buttonRow.Controls.Add(_updateButton);
            accountPanel.Controls.Add(_roleLabel);
            accountPanel.Controls.Add(buttonRow);

            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(_versionLabel);
            header.Controls.Add(accountPanel);
            accountPanel.BringToFront();

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = MasterTheme.Canvas,
                Padding = new Padding(16, 12, 16, 8),
            };
            body.Controls.Add(gridCard);

            Controls.Add(body);
            Controls.Add(logPanel);
            Controls.Add(toolbar);
            Controls.Add(header);
        }

        private ContextMenuStrip BuildClientMenu()
        {
            var menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.White,
            };

            _menuHeader = new ToolStripLabel("Send to selected PC")
            {
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            };
            menu.Items.Add(_menuHeader);
            menu.Items.Add(new ToolStripSeparator());

            _menuLockButton = CreateMenuCommand("Lock this PC", "lock");
            _menuUnlockButton = CreateMenuCommand("Unlock this PC", "unlock");
            _menuRestartButton = CreateMenuCommand("Restart this PC", "restart");
            _menuShutdownButton = CreateMenuCommand("Shutdown this PC", "shutdown");
            _menuInfoButton = CreateMenuCommand("Get Info", "info");
            _menuViewScreenButton = new ToolStripMenuItem("View Screen")
            {
                ForeColor = MasterTheme.Text,
                Padding = new Padding(4, 3, 4, 3),
            };
            _menuViewScreenButton.Click += async (s, e) => await OpenScreenViewerAsync();
            _menuSendFileButton = new ToolStripMenuItem("Send File to This PC...")
            {
                ForeColor = MasterTheme.Text,
                Padding = new Padding(4, 3, 4, 3),
            };
            _menuSendFileButton.Click += async (s, e) => await ShareFileAsync(false);

            menu.Items.Add(_menuLockButton);
            menu.Items.Add(_menuUnlockButton);
            menu.Items.Add(_menuRestartButton);
            menu.Items.Add(_menuShutdownButton);
            menu.Items.Add(_menuInfoButton);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuViewScreenButton);
            menu.Items.Add(_menuSendFileButton);
            menu.Opening += ClientMenu_Opening;

            return menu;
        }

        private ToolStripMenuItem CreateMenuCommand(string text, string commandType)
        {
            var item = new ToolStripMenuItem(text)
            {
                Tag = commandType,
                ForeColor = MasterTheme.Text,
                Padding = new Padding(4, 3, 4, 3),
            };
            item.Click += async (s, e) => await RunSingleCommandAsync(commandType);
            return item;
        }

        private void Grid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count)
            {
                return;
            }

            _grid.ClearSelection();
            _grid.Rows[e.RowIndex].Selected = true;
            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[0];
        }

        private void ClientMenu_Opening(object sender, CancelEventArgs e)
        {
            var client = GetSelectedClient();
            if (client == null || _busy || _server == null)
            {
                e.Cancel = true;
                return;
            }

            var cursor = _grid.PointToClient(Cursor.Position);
            var hit = _grid.HitTest(cursor.X, cursor.Y);
            if (hit.RowIndex < 0)
            {
                e.Cancel = true;
                return;
            }

            _menuHeader.Text = "Send command to " + client.DisplayName;
            _menuRestartButton.Visible = _session.IsAdministrator;
            _menuShutdownButton.Visible = _session.IsAdministrator;
            _menuInfoButton.Visible = _session.IsAdministrator;
            _menuViewScreenButton.Visible = true;
            _menuSendFileButton.Visible = true;
        }

        private LanClientInfo GetSelectedClient()
        {
            var row = _grid.CurrentRow;
            if (row == null || !row.Selected)
            {
                return null;
            }

            var clientId = row.Tag as string;
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return null;
            }

            return _visibleClients.FirstOrDefault(c =>
                string.Equals(c.ClientId, clientId, StringComparison.OrdinalIgnoreCase));
        }

        private void ApplyRoleUi()
        {
            _roleLabel.Text = _session.IsAdministrator
                ? "Administrator  ·  full console control"
                : "Teacher: " + _session.DisplayName + "  ·  active lab only";

            if (_session.IsTeacher)
            {
                _lockButton.Text = "Lock My Lab";
                _unlockButton.Text = "Unlock My Lab";
                _shareButton.Text = "Share File to My Lab";
                _restartButton.Visible = false;
                _shutdownButton.Visible = false;
                _infoButton.Visible = false;
                _syncButton.Visible = false;
                _settingsButton.Visible = false;
                _passwordButton.Visible = false;
                _accountsButton.Visible = false;
                _updateButton.Visible = false;
                _menuRestartButton.Visible = false;
                _menuShutdownButton.Visible = false;
                _menuInfoButton.Visible = false;
                _scopeLabel.Text = "Schedule: loading...";
            }
            else
            {
                _lockButton.Text = "Lock All";
                _unlockButton.Text = "Unlock All";
                _shareButton.Text = "Share File to All";
                _scopeLabel.Text = "Scope: all connected clients";
            }
        }

        private static Button CreateHeaderButton(string text, int width)
        {
            var button = new Button
            {
                Text = text,
                Width = width,
                Height = 28,
                BackColor = Color.FromArgb(92, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 0, 0, 0),
                Font = new Font("Segoe UI", 9),
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(210, 160, 160);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(150, 30, 30);
            return button;
        }

        private static Button CreatePrimaryButton(string text, int width)
        {
            var button = new Button
            {
                Text = text,
                Width = width,
                Height = 34,
                Margin = new Padding(0, 0, 4, 0),
                BackColor = MasterTheme.Maroon,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = MasterTheme.MaroonDark;
            return button;
        }

        private static Button CreateSecondaryButton(string text, int width)
        {
            var button = new Button
            {
                Text = text,
                Width = width,
                Height = 34,
                Margin = new Padding(0, 0, 4, 0),
                BackColor = Color.White,
                ForeColor = MasterTheme.Maroon,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f),
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(214, 186, 186);
            button.FlatAppearance.MouseOverBackColor = MasterTheme.MaroonSoft;
            return button;
        }

        private void ChangeAdminPassword()
        {
            if (!_session.IsAdministrator || _busy)
            {
                return;
            }

            using (var dialog = new MasterChangePasswordForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                MasterCredentials.Save(dialog.NewPassword);
                AppendLog("Administrator password changed.");
                MessageBox.Show(this, "The administrator password was changed.",
                    "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OpenTeacherAccounts()
        {
            if (!_session.IsAdministrator || _busy)
            {
                return;
            }

            using (var dialog = new MasterTeacherAccountsForm())
            {
                dialog.ShowDialog(this);
            }
        }

        private async Task InitializeAsync()
        {
            if (_session.IsTeacher)
            {
                await RefreshTeacherContextAsync(true);
                if (IsDisposed)
                {
                    return;
                }

                _contextTimer = new System.Windows.Forms.Timer { Interval = 30000 };
                _contextTimer.Tick += async (s, e) =>
                {
                    if (!_busy)
                    {
                        await RefreshTeacherContextAsync(false);
                    }
                };
                _contextTimer.Start();
            }

            InitializeHost();

            if (_session.IsAdministrator && MasterConfig.UpdateCheckOnStartup)
            {
                await CheckForUpdatesAsync(true);
            }
        }

        private async Task CheckForUpdatesAsync(bool startup)
        {
            if (_busy || _checkingUpdates || !_session.IsAdministrator)
            {
                return;
            }

            _checkingUpdates = true;
            _updateButton.Enabled = false;
            _updateButton.Text = "Checking...";
            Cursor = Cursors.WaitCursor;

            try
            {
                var info = await MasterUpdater.CheckForUpdateAsync();

                if (info == null)
                {
                    if (!startup)
                    {
                        MessageBox.Show(this,
                            "LABSYNC Master PC is up to date (v" + MasterConfig.Version + ").",
                            "Check for Updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }

                    return;
                }

                var notes = string.IsNullOrWhiteSpace(info.ReleaseNotes) ? "(no release notes)" : info.ReleaseNotes;
                var answer = MessageBox.Show(this,
                    "A new version is available: v" + info.Version + Environment.NewLine +
                    "Installed version: v" + MasterConfig.Version + Environment.NewLine + Environment.NewLine +
                    notes + Environment.NewLine + Environment.NewLine +
                    "Download and install it now? The Master PC will restart.",
                    "Update Available", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (answer != DialogResult.Yes)
                {
                    return;
                }

                _updateButton.Text = "Downloading...";
                var staging = await MasterUpdater.DownloadAndStageAsync(info);
                if (staging == null)
                {
                    MessageBox.Show(this,
                        "The update could not be downloaded. Check the connection and try again.",
                        "Update Available", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                AppendLog("Update v" + info.Version + " downloaded. Installing...");

                var installDirectory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                MasterUpdater.StartSelfUpdate(staging, installDirectory);

                MessageBox.Show(this,
                    "LABSYNC Master PC is updating and will restart automatically.",
                    "Update Available", MessageBoxButtons.OK, MessageBoxIcon.Information);

                SignOutRequested = false;
                Close();
            }
            catch (Exception ex)
            {
                AppendLog("Update failed: " + ex.Message);
                if (!startup)
                {
                    MessageBox.Show(this, "Update failed: " + ex.Message,
                        "Check for Updates", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _checkingUpdates = false;
                Cursor = Cursors.Default;
                if (!IsDisposed && _updateButton != null)
                {
                    _updateButton.Text = "Check for Updates";
                    _updateButton.Enabled = !_busy;
                }
            }
        }

        private void InitializeHost()
        {
            var settings = MasterSettingsStore.Load();
            _settings = settings;

            byte[] key;
            if (!MasterSettingsStore.TryReadSecret(settings.Secret, out key))
            {
                AppendLog("Network is not configured. Set a port and shared secret.");
                _statusLabel.Text = "Network not configured.";
                if (_session.IsAdministrator)
                {
                    OpenSettings();
                }
                else
                {
                    MessageBox.Show(this,
                        "The Master PC network has not been configured. Ask the administrator to set it up.",
                        "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            StartHost(settings);
        }

        private void StartHost(MasterSettings settings)
        {
            try
            {
                byte[] key;
                if (settings == null || !MasterSettingsStore.TryReadSecret(settings.Secret, out key))
                {
                    throw new InvalidOperationException("Enter a shared secret (Base64, at least 16 bytes).");
                }

                StopHost();

                var server = new LanHostServer(settings.Port, key);
                server.ClientsChanged += Server_ClientsChanged;
                server.CommandCompleted += Server_CommandCompleted;
                server.Log += Server_Log;
                _server = server;
                _settings = settings;
                server.Start();
                RefreshClients();
            }
            catch (Exception ex)
            {
                StopHost();
                AppendLog("Master PC listener failed: " + ex.Message);
                _statusLabel.Text = "Listener stopped: " + ex.Message;
                MessageBox.Show(this, ex.Message, "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void StopHost()
        {
            if (_contextTimer != null)
            {
                _contextTimer.Stop();
                _contextTimer.Dispose();
                _contextTimer = null;
            }

            var server = _server;
            _server = null;
            CloseWallIfOpen();
            CloseAllViewers();
            if (server == null)
            {
                return;
            }

            try
            {
                server.ClientsChanged -= Server_ClientsChanged;
                server.CommandCompleted -= Server_CommandCompleted;
                server.Log -= Server_Log;
                server.Dispose();
            }
            catch
            {
            }
        }

        private void OpenSettings()
        {
            if (!_session.IsAdministrator)
            {
                return;
            }

            using (var dialog = new MasterSettingsForm(_settings ?? MasterSettingsStore.Load()))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    if (_server == null)
                    {
                        _statusLabel.Text = "Listener stopped. Configure the network to start.";
                    }
                    return;
                }

                try
                {
                    MasterSettingsStore.Save(dialog.Settings);
                    StartHost(dialog.Settings);
                }
                catch (Exception ex)
                {
                    AppendLog("Network settings could not be applied: " + ex.Message);
                    MessageBox.Show(this, "Network settings could not be applied: " + ex.Message,
                        "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void Server_ClientsChanged()
        {
            SafeInvoke(RefreshClients);
        }

        private void Server_CommandCompleted(LanCommandResult result)
        {
            var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";
            AppendLog(actor + " -> " + (result.TargetName ?? "PC") + ": " + result.CommandType + " " +
                      (result.Status ?? "unknown") + " - " + (result.Result ?? string.Empty));
        }

        private void Server_Log(string message)
        {
            AppendLog(message);
        }

        private void RefreshClients()
        {
            if (IsDisposed)
            {
                return;
            }

            var server = _server;
            var clients = server != null ? server.GetClients() : new List<LanClientInfo>();

            if (_session.IsTeacher)
            {
                var activeCodes = GetActiveLaboratoryCodes();
                clients = clients
                    .Where(client => !string.IsNullOrWhiteSpace(client.LaboratoryCode)
                        && activeCodes.Contains(client.LaboratoryCode.Trim()))
                    .ToList();
            }

            _visibleClients = clients;
            _grid.Rows.Clear();

            foreach (var client in clients)
            {
                var index = _grid.Rows.Add(
                    client.DisplayName,
                    client.Hostname,
                    client.LaboratoryCode,
                    client.UnitNumber?.ToString("00") ?? string.Empty,
                    client.AgentStatus,
                    client.LockState,
                    client.Version,
                    client.LastSeenUtc == default(DateTime)
                        ? string.Empty
                        : client.LastSeenUtc.ToLocalTime().ToString("HH:mm:ss"));

                var row = _grid.Rows[index];
                row.Tag = client.ClientId;
                var locked = string.Equals(client.LockState, "locked", StringComparison.OrdinalIgnoreCase);
                row.Cells[5].Style.ForeColor = locked ? MasterTheme.Danger : MasterTheme.Success;
                row.Cells[5].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                row.Cells[4].Style.ForeColor = string.Equals(client.AgentStatus, "Online", StringComparison.OrdinalIgnoreCase)
                    ? MasterTheme.Success
                    : MasterTheme.Muted;
            }

            CloseOrphanViewers();
            var wall = _wallForm;
            if (wall != null && !wall.IsDisposed)
            {
                wall.UpdateClients(_visibleClients.ToList());
            }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (_server == null)
            {
                _statusLabel.Text = "Listener stopped.";
                return;
            }

            if (_session.IsTeacher)
            {
                var active = _context.Laboratories.Where(lab => lab.Active).ToList();
                if (active.Count == 0)
                {
                    _statusLabel.Text = "No active scheduled laboratory right now.";
                }
                else if (_visibleClients.Count == 0)
                {
                    _statusLabel.Text = "No connected clients in your active laboratory.";
                }
                else
                {
                    _statusLabel.Text = _visibleClients.Count + " client(s) in your active laboratory.";
                }
            }
            else
            {
                _statusLabel.Text = _visibleClients.Count == 0
                    ? "No clients connected. Listening on port " + _server.Port + "."
                    : _visibleClients.Count + " client(s) connected. Listening on port " + _server.Port + ".";
            }
        }

        private HashSet<string> GetActiveLaboratoryCodes()
        {
            return new HashSet<string>(_context.ActiveLaboratoryCodes(), StringComparer.OrdinalIgnoreCase);
        }

        private async Task<bool> RefreshTeacherContextAsync(bool showErrors)
        {
            if (_session == null || !_session.IsTeacher)
            {
                return true;
            }

            if (_refreshingContext)
            {
                return _contextReady;
            }

            _refreshingContext = true;
            try
            {
                var result = await _api.GetContextAsync(_session.Token, CancellationToken.None);

                if (!result.Success)
                {
                    _contextReady = false;
                    UpdateScopeLabel();

                    if (result.IsUnauthorized)
                    {
                        if (showErrors)
                        {
                            MessageBox.Show(this, result.Error, "Master PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        RequestSignOut();
                        return false;
                    }

                    if (showErrors)
                    {
                        AppendLog("Schedule refresh failed: " + result.Error);
                        MessageBox.Show(this, result.Error, "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    _statusLabel.Text = "Schedule unavailable: " + result.Error;
                    return false;
                }

                _context = result.Context ?? new TeacherContext();
                _contextReady = true;
                UpdateScopeLabel();
                RefreshClients();
                return true;
            }
            finally
            {
                _refreshingContext = false;
            }
        }

        private void UpdateScopeLabel()
        {
            if (!_session.IsTeacher)
            {
                _scopeLabel.Text = "Scope: all connected clients";
                return;
            }

            var active = _context.Laboratories.Where(lab => lab.Active).ToList();
            _scopeLabel.Text = active.Count == 0
                ? "Schedule: no active laboratory"
                : "Schedule: " + string.Join(", ", active.Select(lab => lab.Code + " - " + lab.Name));
        }

        private async Task RunSingleCommandAsync(string type)
        {
            if (_busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_session.IsTeacher
                && !string.Equals(type, "lock", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(type, "unlock", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var client = GetSelectedClient();
            if (client == null)
            {
                MessageBox.Show(this, "Select a client PC first.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _busy = true;
            SetBusy(true);
            try
            {
                if (_session.IsTeacher)
                {
                    var refreshed = await RefreshTeacherContextAsync(true);
                    if (!refreshed)
                    {
                        return;
                    }

                    client = _visibleClients.FirstOrDefault(c =>
                        string.Equals(c.ClientId, client.ClientId, StringComparison.OrdinalIgnoreCase));
                    if (client == null)
                    {
                        MessageBox.Show(this,
                            "That PC is no longer in your active scheduled laboratory.", "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                if (type == "restart" || type == "shutdown")
                {
                    var verb = type == "restart" ? "restart" : "shut down";
                    if (MessageBox.Show(this,
                            "This will " + verb + " " + client.DisplayName +
                            " (" + client.Hostname + ").\r\n\r\nContinue?",
                            "Master PC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        return;
                    }
                }

                ISet<string> targetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    client.ClientId,
                };
                var result = await server.SendBulkCommandAsync(type, null, targetIds);
                var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";
                AppendLog(actor + ": " + (result.Sent > 0
                    ? type + " sent to " + client.DisplayName + "."
                    : type + " could not be sent to " + client.DisplayName + "."));
                RefreshClients();
            }
            catch (Exception ex)
            {
                AppendLog("Command failed: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async Task OpenScreenViewerAsync()
        {
            if (_busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var client = GetSelectedClient();
            if (client == null)
            {
                MessageBox.Show(this, "Select a client PC first.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            MasterScreenViewerForm existing;
            if (_viewers.TryGetValue(client.ClientId, out existing) && existing != null && !existing.IsDisposed)
            {
                existing.Activate();
                return;
            }

            _busy = true;
            SetBusy(true);
            try
            {
                if (_session.IsTeacher)
                {
                    var refreshed = await RefreshTeacherContextAsync(true);
                    if (!refreshed)
                    {
                        return;
                    }

                    client = _visibleClients.FirstOrDefault(c =>
                        string.Equals(c.ClientId, client.ClientId, StringComparison.OrdinalIgnoreCase));
                    if (client == null)
                    {
                        MessageBox.Show(this,
                            "That PC is no longer in your active scheduled laboratory.", "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                CloseWallIfOpen();

                if (_viewers.TryGetValue(client.ClientId, out existing) && existing != null && !existing.IsDisposed)
                {
                    existing.Activate();
                    return;
                }

                var clientId = client.ClientId;
                var displayName = client.DisplayName;
                var hostname = client.Hostname;
                var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";

                var streamId = await server.StartScreenStreamAsync(clientId);
                if (string.IsNullOrEmpty(streamId))
                {
                    AppendLog(actor + ": screen view could not be started for " + displayName + ".");
                    MessageBox.Show(this, displayName + " is no longer connected.", "Screen View",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshClients();
                    return;
                }

                var viewer = new MasterScreenViewerForm(server, clientId, displayName, hostname, streamId);
                _viewers[clientId] = viewer;
                viewer.FormClosed += (s, e) =>
                {
                    MasterScreenViewerForm removed;
                    if (_viewers.TryGetValue(clientId, out removed) && ReferenceEquals(removed, viewer))
                    {
                        _viewers.Remove(clientId);
                    }
                };
                viewer.Show(this);
                AppendLog(actor + ": viewing screen of " + displayName + ".");
            }
            catch (Exception ex)
            {
                AppendLog("Screen view failed: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Screen View", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async Task OpenLiveMonitorAsync()
        {
            if (_busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var openWall = _wallForm;
            if (openWall != null && !openWall.IsDisposed)
            {
                if (openWall.WindowState == FormWindowState.Minimized)
                {
                    openWall.WindowState = FormWindowState.Normal;
                }
                openWall.Activate();
                return;
            }

            _busy = true;
            SetBusy(true);
            try
            {
                if (_session.IsTeacher)
                {
                    var refreshed = await RefreshTeacherContextAsync(true);
                    if (!refreshed)
                    {
                        return;
                    }
                    if (GetActiveLaboratoryCodes().Count == 0)
                    {
                        MessageBox.Show(this, "You have no active scheduled laboratory right now.", "Live Monitor",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                if (_server != server)
                {
                    return;
                }

                CloseAllViewers();

                var form = new MasterScreenWallForm(server, _session.IsTeacher, () => _visibleClients.ToList());
                _wallForm = form;
                form.FormClosed += (s, e) =>
                {
                    if (ReferenceEquals(_wallForm, form))
                    {
                        _wallForm = null;
                    }
                };
                try
                {
                    form.Show(this);
                }
                catch
                {
                    if (ReferenceEquals(_wallForm, form))
                    {
                        _wallForm = null;
                    }
                    try { form.Dispose(); } catch { }
                    throw;
                }

                var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";
                var scope = _session.IsTeacher ? "active laboratory" : "all connected PCs";
                AppendLog(actor + ": opened Live Monitor for " + scope + " (" + _visibleClients.Count + " PC(s)).");
            }
            catch (Exception ex)
            {
                AppendLog("Live Monitor failed: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Live Monitor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async Task ShareFileAsync(bool bulk)
        {
            if (_busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            LanClientInfo singleClient = null;
            if (!bulk)
            {
                singleClient = GetSelectedClient();
                if (singleClient == null)
                {
                    MessageBox.Show(this, "Select a client PC first.", "Master PC",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }

            _busy = true;
            SetBusy(true);
            try
            {
                if (_session.IsTeacher)
                {
                    var refreshed = await RefreshTeacherContextAsync(true);
                    if (!refreshed)
                    {
                        return;
                    }

                    if (bulk)
                    {
                        if (GetActiveLaboratoryCodes().Count == 0)
                        {
                            MessageBox.Show(this, "You have no active scheduled laboratory right now.", "Master PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                    }
                    else
                    {
                        singleClient = _visibleClients.FirstOrDefault(c =>
                            string.Equals(c.ClientId, singleClient.ClientId, StringComparison.OrdinalIgnoreCase));
                        if (singleClient == null)
                        {
                            MessageBox.Show(this,
                                "That PC is no longer in your active scheduled laboratory.", "Master PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                    }
                }

                ISet<string> targetIds;
                int targetCount;
                string targetLabel;
                if (bulk)
                {
                    if (_session.IsTeacher)
                    {
                        targetIds = new HashSet<string>(
                            _visibleClients.Select(client => client.ClientId),
                            StringComparer.OrdinalIgnoreCase);
                        targetCount = targetIds.Count;
                        if (targetCount == 0)
                        {
                            MessageBox.Show(this, "No connected clients are in your active laboratory.", "Master PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        targetLabel = "your active laboratory";
                    }
                    else
                    {
                        targetIds = null;
                        targetCount = server.GetClients().Count;
                        if (targetCount == 0)
                        {
                            MessageBox.Show(this, "No client PCs are connected.", "Master PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        targetLabel = "all connected client PCs";
                    }
                }
                else
                {
                    targetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { singleClient.ClientId };
                    targetCount = 1;
                    targetLabel = singleClient.DisplayName + " (" + singleClient.Hostname + ")";
                }

                string filePath;
                using (var picker = new OpenFileDialog
                {
                    Title = bulk ? "Share a file with " + targetLabel : "Send a file to " + targetLabel,
                    Filter = "All files (*.*)|*.*",
                    CheckFileExists = true,
                    Multiselect = false,
                })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }
                    filePath = picker.FileName;
                }

                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    MessageBox.Show(this, "The selected file no longer exists.", "Share File",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (info.Length > LanMedia.MaxFileBytes)
                {
                    MessageBox.Show(this, "The file is too large to share. The maximum is 1 GB.", "Share File",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var fileSize = info.Length;
                var fileName = info.Name;
                var targetPhrase = bulk
                    ? targetCount + " connected PC(s)" +
                      (_session.IsTeacher ? " in your active laboratory" : string.Empty)
                    : targetLabel;
                if (MessageBox.Show(this,
                        "Send \"" + fileName + "\" (" + FormatFileSize(fileSize) + ") to " + targetPhrase + "?",
                        "Share File", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                using (var progress = new MasterFileShareForm(server, filePath, fileSize, targetIds, targetCount))
                {
                    progress.ShowDialog(this);
                    var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";
                    AppendLog(actor + ": " + progress.Summary);
                    if (progress.Failed)
                    {
                        MessageBox.Show(this, progress.Summary, "Share File",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                RefreshClients();
            }
            catch (Exception ex)
            {
                AppendLog("File sharing failed: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Share File", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private void CloseWallIfOpen()
        {
            var wall = _wallForm;
            _wallForm = null;
            if (wall != null && !wall.IsDisposed)
            {
                try { wall.Close(); } catch { }
            }
        }

        private void CloseAllViewers()
        {
            if (_viewers.Count == 0)
            {
                return;
            }

            foreach (var viewer in _viewers.Values.ToList())
            {
                try { viewer.Close(); } catch { }
            }
            _viewers.Clear();
        }

        private void CloseOrphanViewers()
        {
            if (_viewers.Count == 0)
            {
                return;
            }

            var visibleIds = new HashSet<string>(
                _visibleClients.Select(client => client.ClientId),
                StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _viewers.ToList())
            {
                if (!visibleIds.Contains(pair.Key))
                {
                    try { pair.Value.Close(); } catch { }
                    _viewers.Remove(pair.Key);
                }
            }
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes + " B";
            }
            if (bytes < 1024L * 1024)
            {
                return (bytes / 1024.0).ToString("0.0") + " KB";
            }
            if (bytes < 1024L * 1024 * 1024)
            {
                return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            }
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00") + " GB";
        }

        private async Task RunBulkAsync(string type, bool confirm)
        {
            if (_busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_session.IsTeacher
                && !string.Equals(type, "lock", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(type, "unlock", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _busy = true;
            SetBusy(true);
            try
            {
                if (_session.IsTeacher)
                {
                    var refreshed = await RefreshTeacherContextAsync(true);
                    if (!refreshed)
                    {
                        return;
                    }

                    if (GetActiveLaboratoryCodes().Count == 0)
                    {
                        MessageBox.Show(this, "You have no active scheduled laboratory right now.", "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                ISet<string> targetIds = null;
                if (_session.IsTeacher)
                {
                    targetIds = new HashSet<string>(
                        _visibleClients.Select(client => client.ClientId),
                        StringComparer.OrdinalIgnoreCase);

                    if (targetIds.Count == 0)
                    {
                        MessageBox.Show(this, "No connected clients are in your active laboratory.", "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                var targetCount = _session.IsTeacher
                    ? targetIds.Count
                    : server.GetClients().Count;

                if (confirm)
                {
                    if (targetCount == 0)
                    {
                        MessageBox.Show(this, "No client PCs are connected.", "Master PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    var verb = type == "restart" ? "restart" : "shut down";
                    if (MessageBox.Show(this,
                            "This will " + verb + " " + targetCount + " connected client PC(s).\r\n\r\nContinue?",
                            "Master PC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        return;
                    }
                }

                var result = await server.SendBulkCommandAsync(type, null, targetIds);
                var actor = _session.IsTeacher ? "Teacher " + _session.DisplayName : "Administrator";
                AppendLog(actor + ": " + result.Message);
                RefreshClients();
            }
            catch (Exception ex)
            {
                AppendLog("Command failed: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Master PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async Task SyncAdminPasswordAsync()
        {
            if (!_session.IsAdministrator || _busy)
            {
                return;
            }

            var server = _server;
            if (server == null)
            {
                MessageBox.Show(this, "The Master PC listener is not running.", "Master PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string password;
            using (var dialog = new MasterAdminPasswordForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                password = dialog.Password;
            }

            var hash = MasterCredentials.CreateHash(password);

            if (MessageBox.Show(this,
                    "Send this admin password to all connected client PCs?",
                    "Sync Admin Password", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            _busy = true;
            SetBusy(true);
            try
            {
                var result = await server.SendBulkCommandAsync("set_admin_unlock", hash);
                AppendLog("Admin password: " + result.Message);
            }
            catch (Exception ex)
            {
                AppendLog("Admin password sync failed: " + ex.Message);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async Task SwitchAccountAsync()
        {
            if (_busy)
            {
                return;
            }

            if (_session.IsTeacher)
            {
                SetBusy(true);
                await _api.LogoutAsync(_session.Token);
            }

            SignOutRequested = true;
            Close();
        }

        private void RequestSignOut()
        {
            if (_signingOut)
            {
                return;
            }

            _signingOut = true;
            SignOutRequested = true;
            SafeInvoke(Close);
        }

        private void SetBusy(bool busy)
        {
            _lockButton.Enabled = !busy;
            _unlockButton.Enabled = !busy;
            _restartButton.Enabled = !busy;
            _shutdownButton.Enabled = !busy;
            _infoButton.Enabled = !busy;
            _shareButton.Enabled = !busy;
            _wallButton.Enabled = !busy;
            _syncButton.Enabled = !busy;
            _settingsButton.Enabled = !busy;
            _switchButton.Enabled = !busy;
            _passwordButton.Enabled = !busy;
            _accountsButton.Enabled = !busy;
            _updateButton.Enabled = !busy && !_checkingUpdates;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void AddColumn(string name, int weight)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = name,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
        }

        private void AppendLog(string message)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            SafeInvoke(() =>
            {
                _logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
                if (_logBox.TextLength > 200000)
                {
                    _logBox.Text = _logBox.Text.Substring(_logBox.TextLength - 150000);
                }
            });
        }

        private void SafeInvoke(Action action)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch
                {
                }
                return;
            }

            action();
        }
    }
}
