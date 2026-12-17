using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public class MasterFileShareForm : Form
    {
        private readonly LanHostServer _server;
        private readonly string _filePath;
        private readonly long _fileSize;
        private readonly ISet<string> _targetIds;
        private readonly int _targetCount;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly ProgressBar _progress;
        private readonly Label _detailLabel;
        private readonly Button _cancelButton;
        private bool _started;
        private bool _done;
        private int _lastPercent = -1;

        public string Summary { get; private set; } = "File sharing finished.";
        public bool Failed { get; private set; }
        public bool Sent { get; private set; }

        public MasterFileShareForm(
            LanHostServer server,
            string filePath,
            long fileSize,
            ISet<string> targetIds,
            int targetCount)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            _fileSize = fileSize;
            _targetIds = targetIds;
            _targetCount = Math.Max(1, targetCount);

            var fileName = System.IO.Path.GetFileName(filePath);
            Text = "Share File";
            ClientSize = new Size(480, 194);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            MasterTheme.ApplyIcon(this);

            Controls.Add(new Label
            {
                Text = "SHARE FILE",
                ForeColor = MasterTheme.Maroon,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(18, 14),
            });
            Controls.Add(new Label
            {
                Text = fileName,
                ForeColor = MasterTheme.Text,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                AutoSize = false,
                AutoEllipsis = true,
                Location = new Point(18, 42),
                Size = new Size(444, 22),
            });
            Controls.Add(new Label
            {
                Text = FormatBytes(fileSize) + "  ·  to " + _targetCount + " connected PC(s)",
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                Location = new Point(18, 65),
            });

            _progress = new ProgressBar
            {
                Location = new Point(18, 94),
                Size = new Size(444, 20),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous,
            };
            Controls.Add(_progress);

            _detailLabel = new Label
            {
                Text = "Starting...",
                ForeColor = MasterTheme.Muted,
                Font = new Font("Segoe UI", 9),
                AutoSize = false,
                Location = new Point(18, 120),
                Size = new Size(444, 20),
            };
            Controls.Add(_detailLabel);

            _cancelButton = new Button
            {
                Text = "Cancel",
                Width = 92,
                Height = 30,
                Location = new Point(370, 152),
                BackColor = Color.White,
                ForeColor = MasterTheme.Maroon,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f),
            };
            _cancelButton.FlatAppearance.BorderSize = 1;
            _cancelButton.FlatAppearance.BorderColor = Color.FromArgb(214, 186, 186);
            _cancelButton.FlatAppearance.MouseOverBackColor = MasterTheme.MaroonSoft;
            _cancelButton.Click += (s, e) => CancelRequested();
            Controls.Add(_cancelButton);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_started)
            {
                return;
            }
            _started = true;
            _ = RunAsync();
        }

        private async System.Threading.Tasks.Task RunAsync()
        {
            try
            {
                var total = _fileSize * Math.Max(1, _targetCount);
                var result = await _server.SendFileAsync(
                    _filePath,
                    _targetIds,
                    bytes => OnProgress(bytes, total),
                    _cts.Token);
                Summary = result.Message;
                Sent = result.Sent > 0;
                Failed = result.Sent == 0;
                Completed(DialogResult.OK);
            }
            catch (OperationCanceledException)
            {
                Summary = "File sharing cancelled.";
                Completed(DialogResult.Cancel);
            }
            catch (Exception ex)
            {
                Failed = true;
                Summary = "File sharing failed: " + ex.Message;
                Completed(DialogResult.Cancel);
            }
        }

        private void OnProgress(long bytes, long total)
        {
            if (_done || IsDisposed)
            {
                return;
            }

            var percent = total <= 0 ? 100 : (int)Math.Min(100, (bytes * 100L) / total);
            if (percent == _lastPercent)
            {
                return;
            }
            _lastPercent = percent;

            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (_done || IsDisposed)
                    {
                        return;
                    }
                    _progress.Value = Math.Max(0, Math.Min(100, percent));
                    _detailLabel.Text = percent + "%  ·  " + FormatBytes(Math.Min(bytes, total)) +
                                        " of " + FormatBytes(total);
                }));
            }
            catch
            {
            }
        }

        private void Completed(DialogResult result)
        {
            if (_done)
            {
                return;
            }
            _done = true;

            try
            {
                if (IsDisposed)
                {
                    return;
                }
                DialogResult = result;
                if (!IsDisposed)
                {
                    Close();
                }
            }
            catch
            {
            }
        }

        private void CancelRequested()
        {
            if (_done || !_cancelButton.Enabled)
            {
                return;
            }
            _cancelButton.Enabled = false;
            _cancelButton.Text = "Cancelling...";
            _detailLabel.Text = "Cancelling...";
            try { _cts.Cancel(); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_done)
            {
                e.Cancel = true;
                CancelRequested();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _cts.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }

        private static string FormatBytes(long bytes)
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
    }
}
