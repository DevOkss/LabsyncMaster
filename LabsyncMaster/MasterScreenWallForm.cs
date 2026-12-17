using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using labsync_lan;

namespace LabsyncMaster
{
    public class MasterScreenWallForm : Form
    {
        private static readonly Color WallBack = Color.FromArgb(24, 24, 28);
        private static readonly Color TileBack = Color.FromArgb(34, 34, 40);
        private static readonly Color TileHeader = Color.FromArgb(45, 45, 53);
        private static readonly Color TileFooter = Color.FromArgb(28, 28, 34);
        private static readonly Color LiveColor = Color.FromArgb(120, 220, 150);
        private static readonly Color WarnColor = Color.FromArgb(240, 190, 100);
        private static readonly Color NeutralColor = Color.FromArgb(190, 190, 198);

        private readonly LanHostServer _server;
        private readonly bool _isTeacher;
        private readonly Func<List<LanClientInfo>> _clientProvider;
        private readonly ConcurrentDictionary<string, WallTile> _tiles =
            new ConcurrentDictionary<string, WallTile>(StringComparer.OrdinalIgnoreCase);
        private FlowLayoutPanel _grid;
        private Label _emptyLabel;
        private Label _summaryLabel;
        private System.Windows.Forms.Timer _timer;
        private List<LanClientInfo> _pendingClients;
        private bool _started;
        private volatile bool _closed;
        private int _cleaned;

        public MasterScreenWallForm(
            LanHostServer server,
            bool isTeacher,
            Func<List<LanClientInfo>> clientProvider)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _isTeacher = isTeacher;
            _clientProvider = clientProvider;

            Text = _isTeacher ? "Live Monitor - My Lab" : "Live Monitor - All Client PCs";
            ClientSize = new Size(1160, 740);
            MinimumSize = new Size(780, 520);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10);
            BackColor = WallBack;
            MasterTheme.ApplyIcon(this);

            var header = new MasterGradientPanel
            {
                Dock = DockStyle.Top,
                Height = 74,
                TopColor = MasterTheme.Maroon,
                BottomColor = MasterTheme.MaroonDark,
            };
            _summaryLabel = new Label
            {
                Dock = DockStyle.Right,
                Width = 300,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 20, 0),
                ForeColor = Color.FromArgb(245, 225, 225),
                Font = new Font("Segoe UI", 9.5f),
                Text = "No PCs visible",
            };
            header.Controls.Add(_summaryLabel);
            header.Controls.Add(new Label
            {
                Text = "LIVE MONITOR",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 15, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 10),
            });
            header.Controls.Add(new Label
            {
                Text = _isTeacher
                    ? "Active laboratory only  ·  live grid  ·  view-only  ·  ~2 fps"
                    : "All connected client PCs  ·  live grid  ·  view-only  ·  ~2 fps",
                ForeColor = Color.FromArgb(235, 210, 210),
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(22, 43),
            });

            var content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = WallBack,
            };
            _grid = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = WallBack,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(10),
            };
            _emptyLabel = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = WallBack,
                ForeColor = Color.FromArgb(160, 160, 172),
                Font = new Font("Segoe UI", 11.5f),
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(24),
                Visible = false,
            };
            content.Controls.Add(_grid);
            content.Controls.Add(_emptyLabel);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                BackColor = Color.FromArgb(32, 32, 38),
            };
            footer.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 16, 0),
                ForeColor = Color.FromArgb(160, 160, 170),
                Font = new Font("Segoe UI", 8.5f),
                Text = "Live screens update at about 2 fps. Close this window to stop all streams.",
            });

            Controls.Add(content);
            Controls.Add(footer);
            Controls.Add(header);
        }

        public void UpdateClients(IEnumerable<LanClientInfo> clients)
        {
            if (_closed || IsDisposed)
            {
                return;
            }

            var normalized = NormalizeClients(clients);
            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (_closed || IsDisposed)
                        {
                            return;
                        }
                        if (!_started)
                        {
                            _pendingClients = normalized;
                            return;
                        }
                        UpdateClientsCore(normalized);
                    }));
                }
                catch
                {
                }
                return;
            }

            if (!_started)
            {
                _pendingClients = normalized;
                return;
            }

            UpdateClientsCore(normalized);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            StartWall();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            CleanupWall();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CleanupWall();
            }
            base.Dispose(disposing);
        }

        private void StartWall()
        {
            if (_started || _closed)
            {
                return;
            }

            _started = true;
            _server.ScreenFrame += OnScreenFrame;

            _timer = new System.Windows.Forms.Timer { Interval = 500 };
            _timer.Tick += Timer_Tick;
            _timer.Start();

            List<LanClientInfo> initial;
            if (_pendingClients != null)
            {
                initial = _pendingClients;
                _pendingClients = null;
            }
            else
            {
                initial = LoadInitialClients();
            }
            UpdateClientsCore(initial);
        }

        private List<LanClientInfo> LoadInitialClients()
        {
            if (_clientProvider == null)
            {
                return new List<LanClientInfo>();
            }

            try
            {
                return NormalizeClients(_clientProvider());
            }
            catch
            {
                return new List<LanClientInfo>();
            }
        }

        private static List<LanClientInfo> NormalizeClients(IEnumerable<LanClientInfo> clients)
        {
            var result = new List<LanClientInfo>();
            if (clients == null)
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var client in clients)
            {
                if (client == null || string.IsNullOrWhiteSpace(client.ClientId))
                {
                    continue;
                }
                if (seen.Add(client.ClientId))
                {
                    result.Add(client);
                }
            }
            return result;
        }

        private void UpdateClientsCore(IEnumerable<LanClientInfo> clients)
        {
            if (_closed || IsDisposed)
            {
                return;
            }

            var list = NormalizeClients(clients);
            var incoming = new Dictionary<string, LanClientInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var client in list)
            {
                incoming[client.ClientId] = client;
            }

            foreach (var pair in _tiles.ToArray())
            {
                if (!incoming.ContainsKey(pair.Key))
                {
                    RemoveTile(pair.Key, pair.Value);
                }
            }

            foreach (var client in list)
            {
                WallTile tile;
                if (_tiles.TryGetValue(client.ClientId, out tile) && tile != null && !tile.Removed)
                {
                    ApplyClientInfo(tile, client);
                }
                else
                {
                    CreateTile(client);
                }
            }

            UpdateSummaryAndEmpty();
        }

        private void CreateTile(LanClientInfo client)
        {
            var tile = new WallTile(client);
            UpdateTileLabels(tile, client);
            _tiles[client.ClientId] = tile;
            _grid.Controls.Add(tile.Root);
            _ = StartTileStreamAsync(tile);
        }

        private void ApplyClientInfo(WallTile tile, LanClientInfo client)
        {
            tile.Info = client;
            UpdateTileLabels(tile, client);

            if (tile.ConnectedUtc == client.ConnectedUtc)
            {
                return;
            }

            string oldStreamId;
            bool canStart;
            lock (tile.Sync)
            {
                tile.Generation++;
                tile.ConnectedUtc = client.ConnectedUtc;
                oldStreamId = tile.StreamId;
                tile.StreamId = null;
                tile.NextRetryUtc = DateTime.MinValue;
                canStart = !tile.Starting;
            }

            tile.GotFrame = false;
            tile.LastFrameUtc = default(DateTime);
            tile.LastBytes = 0;
            tile.CreatedUtc = DateTime.UtcNow;
            if (!tile.Video.IsDisposed)
            {
                var oldImage = tile.Video.Image;
                tile.Video.Image = null;
                try { oldImage?.Dispose(); } catch { }
            }
            SetStatus(tile, "Starting screen stream...", NeutralColor);

            if (!string.IsNullOrEmpty(oldStreamId))
            {
                StopStream(tile.ClientId, oldStreamId);
            }
            if (canStart)
            {
                _ = StartTileStreamAsync(tile);
            }
        }

        private static void UpdateTileLabels(WallTile tile, LanClientInfo client)
        {
            var name = string.IsNullOrWhiteSpace(client.DisplayName) ? client.ClientId : client.DisplayName;
            if (!string.Equals(tile.TitleLabel.Text, name, StringComparison.Ordinal))
            {
                tile.TitleLabel.Text = name;
            }

            var hostname = client.Hostname ?? string.Empty;
            if (!string.Equals(tile.HostLabel.Text, hostname, StringComparison.Ordinal))
            {
                tile.HostLabel.Text = hostname;
            }

            var state = (client.LockState ?? string.Empty).Trim();
            var locked = string.Equals(state, "locked", StringComparison.OrdinalIgnoreCase);
            var unlocked = string.Equals(state, "unlocked", StringComparison.OrdinalIgnoreCase);
            if (locked)
            {
                tile.LockLabel.Text = "LOCKED";
                tile.LockLabel.ForeColor = Color.FromArgb(255, 130, 130);
            }
            else if (unlocked)
            {
                tile.LockLabel.Text = "UNLOCKED";
                tile.LockLabel.ForeColor = Color.FromArgb(180, 180, 190);
            }
            else
            {
                tile.LockLabel.Text = string.Empty;
            }
            tile.LockLabel.Visible = locked || unlocked;
        }

        private async Task StartTileStreamAsync(WallTile tile)
        {
            if (_closed || IsDisposed || tile == null || tile.Removed || tile.Closed)
            {
                return;
            }

            int generation;
            lock (tile.Sync)
            {
                if (tile.Starting || tile.Removed || tile.Closed || !string.IsNullOrEmpty(tile.StreamId))
                {
                    return;
                }
                tile.Starting = true;
                generation = tile.Generation;
                tile.NextRetryUtc = DateTime.MaxValue;
            }

            if (!tile.GotFrame && !tile.Removed && !tile.Closed)
            {
                SetStatus(tile, "Starting screen stream...", NeutralColor);
            }

            string streamId = null;
            try
            {
                streamId = await _server.StartScreenStreamAsync(tile.ClientId);
            }
            catch
            {
                streamId = null;
            }

            var orphan = false;
            var restart = false;
            lock (tile.Sync)
            {
                tile.Starting = false;
                if (_closed || tile.Removed || tile.Closed)
                {
                    orphan = !string.IsNullOrEmpty(streamId);
                }
                else if (tile.Generation != generation)
                {
                    orphan = !string.IsNullOrEmpty(streamId);
                    tile.NextRetryUtc = DateTime.MinValue;
                    restart = true;
                }
                else if (!string.IsNullOrEmpty(streamId))
                {
                    tile.StreamId = streamId;
                    tile.NextRetryUtc = DateTime.MaxValue;
                }
                else
                {
                    tile.StreamId = null;
                    tile.NextRetryUtc = DateTime.UtcNow.AddSeconds(3);
                }
            }

            if (orphan)
            {
                StopStream(tile.ClientId, streamId);
            }
            if (restart && !_closed && !IsDisposed && !tile.Removed)
            {
                _ = StartTileStreamAsync(tile);
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_closed || IsDisposed)
            {
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var tile in _tiles.Values)
            {
                if (tile == null || tile.Removed)
                {
                    continue;
                }

                UpdateTileStatus(tile, now);

                bool retry;
                lock (tile.Sync)
                {
                    retry = !tile.Starting
                        && string.IsNullOrEmpty(tile.StreamId)
                        && now >= tile.NextRetryUtc
                        && !tile.Removed
                        && !tile.Closed;
                }
                if (retry)
                {
                    _ = StartTileStreamAsync(tile);
                }
            }
        }

        private void OnScreenFrame(LanScreenFrame frame)
        {
            if (_closed || frame == null || frame.Jpeg == null || frame.Jpeg.Length == 0)
            {
                return;
            }

            WallTile tile;
            if (!_tiles.TryGetValue(frame.ClientId ?? string.Empty, out tile)
                || tile == null || tile.Removed || tile.Closed)
            {
                return;
            }
            if (Interlocked.Exchange(ref tile.Pending, 1) == 1)
            {
                return;
            }

            Image image;
            try
            {
                using (var stream = new MemoryStream(frame.Jpeg))
                using (var decoded = Image.FromStream(stream))
                {
                    image = new Bitmap(decoded);
                }
            }
            catch
            {
                Interlocked.Exchange(ref tile.Pending, 0);
                return;
            }

            var bytes = frame.Jpeg.Length;
            var at = DateTime.UtcNow;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    try
                    {
                        if (_closed || IsDisposed || tile.Removed || tile.Closed || tile.Root.IsDisposed)
                        {
                            image.Dispose();
                            return;
                        }

                        var old = tile.Video.Image;
                        tile.Video.Image = image;
                        image = null;
                        try { old?.Dispose(); } catch { }

                        tile.GotFrame = true;
                        tile.LastFrameUtc = at;
                        tile.LastBytes = bytes;
                        UpdateTileStatus(tile, DateTime.UtcNow);
                    }
                    catch
                    {
                        try { image?.Dispose(); } catch { }
                    }
                    finally
                    {
                        Interlocked.Exchange(ref tile.Pending, 0);
                    }
                }));
            }
            catch
            {
                try { image?.Dispose(); } catch { }
                Interlocked.Exchange(ref tile.Pending, 0);
            }
        }

        private static void UpdateTileStatus(WallTile tile, DateTime nowUtc)
        {
            if (tile == null || tile.Removed || tile.Closed)
            {
                return;
            }

            if (tile.GotFrame)
            {
                var local = tile.LastFrameUtc.ToLocalTime().ToString("HH:mm:ss");
                if ((nowUtc - tile.LastFrameUtc).TotalSeconds > 3.5)
                {
                    SetStatus(tile, "Last frame " + local + " — waiting for the next frame...", WarnColor);
                }
                else
                {
                    SetStatus(tile, "Live  ·  " + local + "  ·  " + FormatFrameSize(tile.LastBytes), LiveColor);
                }
                return;
            }

            if ((nowUtc - tile.CreatedUtc).TotalSeconds >= 3.5)
            {
                SetStatus(tile, "No frames yet — the client agent may need an update.", WarnColor);
            }
            else
            {
                SetStatus(tile, tile.Starting ? "Starting screen stream..." : "Waiting for frames...", NeutralColor);
            }
        }

        private static void SetStatus(WallTile tile, string text, Color color)
        {
            if (tile == null || tile.Removed || tile.Closed || tile.StatusLabel.IsDisposed)
            {
                return;
            }
            if (!string.Equals(tile.StatusLabel.Text, text, StringComparison.Ordinal))
            {
                tile.StatusLabel.Text = text;
            }
            if (tile.StatusLabel.ForeColor != color)
            {
                tile.StatusLabel.ForeColor = color;
            }
        }

        private static string FormatFrameSize(int bytes)
        {
            if (bytes < 1024)
            {
                return bytes + " B";
            }
            return (bytes / 1024) + " KB";
        }

        private void UpdateSummaryAndEmpty()
        {
            var count = _tiles.Count;
            _summaryLabel.Text = count == 0
                ? "No PCs visible"
                : count + (count == 1 ? " PC live" : " PCs live");

            if (count == 0)
            {
                _emptyLabel.Text = _isTeacher
                    ? "No connected clients in your active laboratory.\r\n\r\nLive screens will appear here automatically for PCs in the active lab."
                    : "No client PCs are connected.\r\n\r\nLive screens will appear here automatically as PCs join the LAN.";
                _emptyLabel.Visible = true;
                _emptyLabel.BringToFront();
            }
            else
            {
                _grid.BringToFront();
                _emptyLabel.Visible = false;
            }
        }

        private void RemoveTile(string clientId, WallTile tile)
        {
            if (tile == null)
            {
                return;
            }

            tile.Removed = true;
            tile.Closed = true;
            string streamId;
            lock (tile.Sync)
            {
                streamId = tile.StreamId;
                tile.StreamId = null;
            }

            WallTile ignored;
            _tiles.TryRemove(clientId, out ignored);

            try
            {
                if (!tile.Root.IsDisposed)
                {
                    try { _grid.Controls.Remove(tile.Root); } catch { }
                    var image = tile.Video.Image;
                    tile.Video.Image = null;
                    try { image?.Dispose(); } catch { }
                    try { tile.Root.Dispose(); } catch { }
                }
            }
            catch
            {
            }

            if (!string.IsNullOrEmpty(streamId))
            {
                StopStream(clientId, streamId);
            }
        }

        private void StopStream(string clientId, string streamId)
        {
            if (string.IsNullOrEmpty(streamId))
            {
                return;
            }

            try
            {
                var task = _server.StopScreenStreamAsync(clientId, streamId);
                if (task != null)
                {
                    task.ContinueWith(t =>
                    {
                        var ignored = t.Exception;
                    }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                }
            }
            catch
            {
            }
        }

        private void CleanupWall()
        {
            _closed = true;
            if (Interlocked.Exchange(ref _cleaned, 1) != 0)
            {
                return;
            }

            try { _server.ScreenFrame -= OnScreenFrame; } catch { }

            var timer = _timer;
            _timer = null;
            if (timer != null)
            {
                try { timer.Stop(); timer.Dispose(); } catch { }
            }

            foreach (var pair in _tiles.ToArray())
            {
                RemoveTile(pair.Key, pair.Value);
            }
            _tiles.Clear();
        }

        private sealed class WallTile
        {
            public readonly string ClientId;
            public readonly Panel Root;
            public readonly PictureBox Video;
            public readonly Label TitleLabel;
            public readonly Label LockLabel;
            public readonly Label StatusLabel;
            public readonly Label HostLabel;
            public readonly object Sync = new object();

            public LanClientInfo Info;
            public DateTime ConnectedUtc;
            public int Generation;
            public string StreamId;
            public bool Starting;
            public DateTime NextRetryUtc;
            public DateTime CreatedUtc;
            public DateTime LastFrameUtc;
            public int LastBytes;
            public int Pending;
            public bool GotFrame;
            public volatile bool Removed;
            public volatile bool Closed;

            public WallTile(LanClientInfo client)
            {
                ClientId = client.ClientId;
                Info = client;
                ConnectedUtc = client.ConnectedUtc;
                CreatedUtc = DateTime.UtcNow;
                NextRetryUtc = DateTime.MinValue;

                Root = new Panel
                {
                    Size = new Size(344, 260),
                    Margin = new Padding(6),
                    BackColor = TileBack,
                    BorderStyle = BorderStyle.FixedSingle,
                };

                var header = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    BackColor = TileHeader,
                    Padding = new Padding(10, 0, 10, 0),
                };
                TitleLabel = new Label
                {
                    Dock = DockStyle.Fill,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                };
                LockLabel = new Label
                {
                    Dock = DockStyle.Right,
                    Width = 78,
                    TextAlign = ContentAlignment.MiddleRight,
                    ForeColor = Color.FromArgb(180, 180, 190),
                    Font = new Font("Segoe UI", 8, FontStyle.Bold),
                    Visible = false,
                };
                header.Controls.Add(TitleLabel);
                header.Controls.Add(LockLabel);

                Video = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(12, 12, 15),
                    SizeMode = PictureBoxSizeMode.Zoom,
                };

                var footer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 38,
                    BackColor = TileFooter,
                };
                StatusLabel = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 20,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 1, 10, 0),
                    ForeColor = NeutralColor,
                    Font = new Font("Segoe UI", 8.5f),
                    Text = "Waiting for frames...",
                };
                HostLabel = new Label
                {
                    Dock = DockStyle.Bottom,
                    Height = 17,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 10, 0),
                    ForeColor = Color.FromArgb(130, 130, 142),
                    Font = new Font("Segoe UI", 8),
                    Text = string.Empty,
                };
                footer.Controls.Add(StatusLabel);
                footer.Controls.Add(HostLabel);

                Root.Controls.Add(Video);
                Root.Controls.Add(footer);
                Root.Controls.Add(header);
            }
        }
    }
}
