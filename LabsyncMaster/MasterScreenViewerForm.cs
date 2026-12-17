using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterScreenViewerForm : Form
    {
        private readonly LanHostServer _server;
        private readonly string _clientId;
        private readonly string _streamId;
        private PictureBox _video;
        private Label _status;
        private System.Windows.Forms.Timer _warnTimer;
        private Image _current;
        private int _pending;
        private volatile bool _closed;
        private bool _gotFrame;

        public string ClientId => _clientId;

        public MasterScreenViewerForm(
            LanHostServer server,
            string clientId,
            string displayName,
            string hostname,
            string streamId)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _clientId = clientId ?? throw new ArgumentNullException(nameof(clientId));
            _streamId = streamId ?? string.Empty;

            var titleName = string.IsNullOrWhiteSpace(displayName) ? "Client PC" : displayName;
            Text = "Screen View - " + titleName;
            ClientSize = new Size(940, 620);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.FromArgb(18, 18, 22);
            MasterTheme.ApplyIcon(this);

            var header = new MasterGradientPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                TopColor = MasterTheme.Maroon,
                BottomColor = MasterTheme.MaroonDark,
            };
            header.Controls.Add(new Label
            {
                Text = "SCREEN VIEW",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 8),
            });

            var details = new List<string>();
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                details.Add(displayName);
            }
            if (!string.IsNullOrWhiteSpace(hostname)
                && !string.Equals(hostname, displayName, StringComparison.OrdinalIgnoreCase))
            {
                details.Add(hostname);
            }
            header.Controls.Add(new Label
            {
                Text = string.Join("  ·  ", details),
                ForeColor = Color.FromArgb(235, 210, 210),
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(18, 29),
            });

            _video = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(18, 18, 22),
                SizeMode = PictureBoxSizeMode.Zoom,
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                BackColor = Color.FromArgb(32, 32, 38),
            };
            _status = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 14, 0),
                ForeColor = Color.FromArgb(210, 210, 216),
                Font = new Font("Segoe UI", 9),
                Text = "Waiting for frames from " + titleName + "...",
            };
            footer.Controls.Add(_status);
            footer.Controls.Add(new Label
            {
                Dock = DockStyle.Right,
                Width = 300,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 14, 0),
                ForeColor = Color.FromArgb(150, 150, 158),
                Font = new Font("Segoe UI", 9),
                Text = "Live ~2 fps  ·  view-only  ·  encrypted LAN",
            });

            Controls.Add(_video);
            Controls.Add(footer);
            Controls.Add(header);

            _warnTimer = new System.Windows.Forms.Timer { Interval = 3500 };
            _warnTimer.Tick += (s, e) =>
            {
                _warnTimer.Stop();
                if (!_closed && !_gotFrame)
                {
                    _status.Text = "No frames yet — the client agent may need an update.";
                }
            };

            _server.ScreenFrame += OnScreenFrame;
            Shown += (s, e) => _warnTimer.Start();
            FormClosed += OnFormClosed;
        }

        private void OnScreenFrame(LanScreenFrame frame)
        {
            if (_closed || frame == null || frame.Jpeg == null || frame.Jpeg.Length == 0)
            {
                return;
            }
            if (!string.Equals(frame.ClientId, _clientId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (Interlocked.Exchange(ref _pending, 1) == 1)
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
                Interlocked.Exchange(ref _pending, 0);
                return;
            }

            var length = frame.Jpeg.Length;
            var time = DateTime.Now;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (_closed || IsDisposed)
                    {
                        image.Dispose();
                        Interlocked.Exchange(ref _pending, 0);
                        return;
                    }

                    var old = _current;
                    _current = image;
                    _video.Image = image;
                    try { old?.Dispose(); } catch { }

                    if (!_gotFrame)
                    {
                        _gotFrame = true;
                        _warnTimer.Stop();
                    }
                    _status.Text = "Live  ·  " + time.ToString("HH:mm:ss") + "  ·  " + (length / 1024) + " KB";
                    Interlocked.Exchange(ref _pending, 0);
                }));
            }
            catch
            {
                image.Dispose();
                Interlocked.Exchange(ref _pending, 0);
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            _closed = true;
            try { _server.ScreenFrame -= OnScreenFrame; } catch { }
            try { _warnTimer.Stop(); _warnTimer.Dispose(); } catch { }
            try { _video.Image = null; } catch { }
            try { _current?.Dispose(); } catch { }
            _current = null;

            if (!string.IsNullOrEmpty(_streamId))
            {
                try { _ = _server.StopScreenStreamAsync(_clientId, _streamId); } catch { }
            }
        }
    }
}
