using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LabsyncMaster
{
    public static class MasterTheme
    {
        public static readonly Color Maroon = Color.FromArgb(128, 0, 0);
        public static readonly Color MaroonDark = Color.FromArgb(92, 0, 0);
        public static readonly Color MaroonSoft = Color.FromArgb(245, 238, 238);
        public static readonly Color Surface = Color.White;
        public static readonly Color Canvas = Color.FromArgb(238, 238, 242);
        public static readonly Color Border = Color.FromArgb(223, 223, 228);
        public static readonly Color Text = Color.FromArgb(32, 32, 36);
        public static readonly Color Muted = Color.FromArgb(112, 112, 120);
        public static readonly Color Success = Color.FromArgb(46, 160, 67);
        public static readonly Color Danger = Color.FromArgb(200, 40, 40);

        private static Bitmap _logo;
        private static Icon _icon;

        public static Bitmap Logo
        {
            get
            {
                if (_logo == null)
                {
                    _logo = LoadLogo();
                }
                return _logo;
            }
        }

        public static Icon AppIcon
        {
            get
            {
                if (_icon == null)
                {
                    _icon = LoadIcon();
                }
                return _icon;
            }
        }

        public static Image LogoImage(int size)
        {
            var logo = Logo;
            if (logo == null)
            {
                return null;
            }

            var scaled = new Bitmap(size, size);
            using (var graphics = Graphics.FromImage(scaled))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                var ratio = Math.Min((float)size / logo.Width, (float)size / logo.Height);
                var width = (int)(logo.Width * ratio);
                var height = (int)(logo.Height * ratio);
                graphics.DrawImage(logo, (size - width) / 2, (size - height) / 2, width, height);
            }
            return scaled;
        }

        public static void ApplyIcon(Form form)
        {
            try
            {
                if (AppIcon != null)
                {
                    form.Icon = AppIcon;
                }
            }
            catch
            {
            }
        }

        private static Bitmap LoadLogo()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var name = assembly.GetManifestResourceNames()
                    .FirstOrDefaultSafe(n => n.EndsWith("logo.png", StringComparison.OrdinalIgnoreCase));

                if (name == null)
                {
                    return null;
                }

                using (var stream = assembly.GetManifestResourceStream(name))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        memory.Position = 0;
                        using (var temp = Image.FromStream(memory))
                        {
                            return new Bitmap(temp);
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static Icon LoadIcon()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var name = assembly.GetManifestResourceNames()
                    .FirstOrDefaultSafe(n => n.EndsWith("icon.ico", StringComparison.OrdinalIgnoreCase));

                if (name == null)
                {
                    return null;
                }

                using (var stream = assembly.GetManifestResourceStream(name))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        memory.Position = 0;
                        return new Icon(memory);
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }

    public static class EnumerableExtensions
    {
        public static T FirstOrDefaultSafe<T>(this System.Collections.Generic.IEnumerable<T> source, Func<T, bool> predicate)
        {
            if (source == null)
            {
                return default(T);
            }

            foreach (var item in source)
            {
                if (predicate(item))
                {
                    return item;
                }
            }

            return default(T);
        }
    }

    public class MasterCard : Panel
    {
        public int CornerRadius { get; set; } = 10;
        public Color CardBorder { get; set; } = MasterTheme.Border;

        public MasterCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = MasterTheme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? MasterTheme.Canvas);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            using (var path = RoundedPath(rect, CornerRadius))
            {
                using (var fill = new SolidBrush(BackColor))
                {
                    e.Graphics.FillPath(fill, path);
                }

                if (CardBorder.A > 0)
                {
                    using (var pen = new Pen(CardBorder))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
        }

        public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = Math.Max(1, radius * 2);

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }
    }

    public class MasterGradientPanel : Panel
    {
        private Color _topColor = Color.FromArgb(250, 250, 252);
        private Color _bottomColor = Color.FromArgb(232, 232, 238);

        public Color TopColor
        {
            get { return _topColor; }
            set
            {
                _topColor = value;
                base.BackColor = value;
                Invalidate();
            }
        }

        public Color BottomColor
        {
            get { return _bottomColor; }
            set
            {
                _bottomColor = value;
                Invalidate();
            }
        }

        public MasterGradientPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            base.BackColor = _topColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var brush = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                _topColor,
                _bottomColor,
                LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, new Rectangle(0, 0, Width, Height));
            }
        }
    }
}
