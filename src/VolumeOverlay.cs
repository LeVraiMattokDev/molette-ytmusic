using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MoletteYTMusic
{
    // Petit bandeau en bas de l'écran, qui ne prend jamais le focus.
    sealed class VolumeOverlay : Form
    {
        const int WS_EX_TOPMOST = 0x8;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;

        static readonly Color Background = Color.FromArgb(32, 32, 32);
        static readonly Color Track = Color.FromArgb(70, 70, 70);
        static readonly Color Fill = Color.FromArgb(255, 78, 69);

        readonly Timer hideTimer = new Timer { Interval = 1400 };
        readonly float scale;
        readonly Font labelFont;
        readonly Font valueFont;
        float level;

        public VolumeOverlay()
        {
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Background;
            DoubleBuffered = true;
            ClientSize = new Size(Scaled(260), Scaled(64));
            labelFont = new Font("Segoe UI", 9.5f);
            valueFont = new Font("Segoe UI Semibold", 9.5f);

            hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int corners = DWMWCP_ROUND;
            Native.DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(int));
        }

        public void ShowLevel(float value)
        {
            level = value;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - Scaled(48));
            if (!Visible) Show();
            Invalidate();
            hideTimer.Stop();
            hideTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int pad = Scaled(16);
            string percent = Math.Round(level * 100) + " %";
            TextRenderer.DrawText(g, "YouTube Music", labelFont, new Point(pad, Scaled(12)), Color.Gainsboro);
            Size valueSize = TextRenderer.MeasureText(percent, valueFont);
            TextRenderer.DrawText(g, percent, valueFont, new Point(ClientSize.Width - pad - valueSize.Width, Scaled(12)), Color.White);

            var bar = new RectangleF(pad, Scaled(40), ClientSize.Width - 2 * pad, Scaled(6));
            using (var brush = new SolidBrush(Track)) FillPill(g, brush, bar);
            if (level > 0)
            {
                var filled = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * level), bar.Height);
                using (var brush = new SolidBrush(Fill)) FillPill(g, brush, filled);
            }
        }

        static void FillPill(Graphics g, Brush brush, RectangleF r)
        {
            using (var path = new GraphicsPath())
            {
                float d = r.Height;
                path.AddArc(r.X, r.Y, d, d, 90, 180);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        int Scaled(int value)
        {
            return (int)Math.Round(value * scale);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hideTimer.Dispose();
                labelFont.Dispose();
                valueFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
