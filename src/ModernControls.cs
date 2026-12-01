using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BrightnessTray
{
    public class ThemePalette
    {
        public Color WindowBg { get; set; }
        public Color CardBg { get; set; }
        public Color CardBorder { get; set; }
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TrackBg { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color ThumbOuter { get; set; }
        public Color ButtonHover { get; set; }
        public Color BadgeBg { get; set; }

        public static ThemePalette Create(bool dark)
        {
            if (dark)
            {
                return new ThemePalette
                {
                    WindowBg = Color.FromArgb(32, 32, 32),
                    CardBg = Color.FromArgb(44, 44, 44),
                    CardBorder = Color.FromArgb(62, 62, 62),
                    TextPrimary = Color.FromArgb(245, 245, 245),
                    TextSecondary = Color.FromArgb(165, 165, 165),
                    TrackBg = Color.FromArgb(85, 85, 85),
                    Accent = Color.FromArgb(96, 205, 255),
                    AccentHover = Color.FromArgb(128, 218, 255),
                    ThumbOuter = Color.FromArgb(68, 68, 68),
                    ButtonHover = Color.FromArgb(60, 60, 60),
                    BadgeBg = Color.FromArgb(58, 58, 58)
                };
            }
            return new ThemePalette
            {
                WindowBg = Color.FromArgb(243, 243, 243),
                CardBg = Color.FromArgb(255, 255, 255),
                CardBorder = Color.FromArgb(224, 224, 224),
                TextPrimary = Color.FromArgb(26, 26, 26),
                TextSecondary = Color.FromArgb(105, 105, 105),
                TrackBg = Color.FromArgb(204, 204, 204),
                Accent = Color.FromArgb(0, 103, 192),
                AccentHover = Color.FromArgb(0, 120, 212),
                ThumbOuter = Color.FromArgb(255, 255, 255),
                ButtonHover = Color.FromArgb(230, 230, 230),
                BadgeBg = Color.FromArgb(236, 236, 236)
            };
        }
    }

    public class BrightnessSlider : Control
    {
        private int _value = 50;
        private bool _dragging = false;
        private bool _hovering = false;
        private ThemePalette _palette = ThemePalette.Create(true);

        public event EventHandler ValueChanged;

        public BrightnessSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            Height = 28;
            Cursor = Cursors.Hand;
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public void SetPalette(ThemePalette palette)
        {
            _palette = palette;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                Capture = true;
                UpdateFromX(e.X);
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                UpdateFromX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int step = e.Delta > 0 ? 5 : -5;
            SetValueAndNotify(_value + step);
        }

        private void UpdateFromX(int x)
        {
            int pad = 10;
            int trackW = Math.Max(1, Width - pad * 2);
            double ratio = (double)(x - pad) / trackW;
            int next = (int)Math.Round(ratio * 100.0);
            SetValueAndNotify(next);
        }

        private void SetValueAndNotify(int next)
        {
            int clamped = Math.Max(0, Math.Min(100, next));
            if (_value != clamped)
            {
                _value = clamped;
                Invalidate();
                var handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _palette.CardBg);

            int pad = 10;
            int trackH = 4;
            int trackY = (Height - trackH) / 2;
            int trackW = Math.Max(1, Width - pad * 2);

            using (var trackBrush = new SolidBrush(_palette.TrackBg))
            using (var trackPath = RoundedRect(new RectangleF(pad, trackY, trackW, trackH), 2))
            {
                g.FillPath(trackBrush, trackPath);
            }

            float fillW = (float)(trackW * (_value / 100.0));
            if (fillW > 1f)
            {
                Color accent = (_hovering || _dragging) ? _palette.AccentHover : _palette.Accent;
                using (var fillBrush = new SolidBrush(accent))
                using (var fillPath = RoundedRect(new RectangleF(pad, trackY, fillW, trackH), 2))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }

            float thumbX = pad + fillW;
            float thumbY = Height / 2f;
            float outerR = (_dragging || _hovering) ? 9f : 8f;
            float innerR = _dragging ? 4.5f : (_hovering ? 5.5f : 5f);

            using (var outerBrush = new SolidBrush(_palette.ThumbOuter))
            using (var borderPen = new Pen(_palette.CardBorder, 1f))
            {
                g.FillEllipse(outerBrush, thumbX - outerR, thumbY - outerR, outerR * 2, outerR * 2);
                g.DrawEllipse(borderPen, thumbX - outerR, thumbY - outerR, outerR * 2, outerR * 2);
            }

            using (var innerBrush = new SolidBrush(_palette.Accent))
            {
                g.FillEllipse(innerBrush, thumbX - innerR, thumbY - innerR, innerR * 2, innerR * 2);
            }
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            if (bounds.Width < d) d = bounds.Width;
            if (bounds.Height < d) d = bounds.Height;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public static class Win11Helper
    {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static void ApplyRoundedCorners(IntPtr hwnd)
        {
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch
            {
            }
        }

        public static Icon CreateSunTrayIcon(bool darkTaskbar)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color fg = darkTaskbar ? Color.FromArgb(255, 220, 90) : Color.FromArgb(230, 140, 0);
                using (var pen = new Pen(fg, 2.4f))
                using (var brush = new SolidBrush(fg))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;

                    float cx = 16f, cy = 16f;
                    g.FillEllipse(brush, cx - 5.5f, cy - 5.5f, 11f, 11f);

                    for (int i = 0; i < 8; i++)
                    {
                        double angle = i * Math.PI / 4.0;
                        float x1 = cx + (float)(Math.Cos(angle) * 8.5);
                        float y1 = cy + (float)(Math.Sin(angle) * 8.5);
                        float x2 = cx + (float)(Math.Cos(angle) * 12.2);
                        float y2 = cy + (float)(Math.Sin(angle) * 12.2);
                        g.DrawLine(pen, x1, y1, x2, y2);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        public static Icon CreateNumberTrayIcon(int brightness, bool darkTaskbar)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                string text = Math.Max(0, Math.Min(100, brightness)).ToString();
                float fontSize = text.Length >= 3 ? 18f : 25f;
                Color fg = darkTaskbar ? Color.White : Color.Black;

                using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(fg))
                using (var sf = new StringFormat(StringFormat.GenericTypographic))
                {
                    sf.FormatFlags |= StringFormatFlags.NoWrap;
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, font, brush, new RectangleF(-2, 0, 36, 32), sf);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
