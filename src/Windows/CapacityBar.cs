using System;
using System.Drawing;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>
    /// A thin bar with an optional sentence above it. Used for how full the disc will be (green, amber near the
    /// limit, red over it) and, without text, as the progress bar while burning.
    /// </summary>
    public class CapacityBar : Control
    {
        Theme theme = Theme.Light;
        double fraction;
        bool over, progress;
        string lead = "", tail = "";

        public CapacityBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Progress mode: accent colour, no text.</summary>
        public bool Progress
        {
            get { return progress; }
            set { progress = value; Invalidate(); }
        }

        public void SetTheme(Theme value)
        {
            theme = value;
            Invalidate();
        }

        public void SetValue(double used, bool overflow)
        {
            fraction = Math.Max(0, Math.Min(1, used));
            over = overflow;
            Invalidate();
        }

        /// <summary>One sentence in two parts: the first in the normal colour, the second coloured by how full the disc is.</summary>
        public void SetText(string first, string second)
        {
            lead = first ?? "";
            tail = second ?? "";
            Invalidate();
        }

        Color FillColor
        {
            get
            {
                if (progress) return theme.Accent;
                if (over) return theme.Danger;
                return fraction > 0.97 ? theme.Warning : theme.Success;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : theme.Back);
            int barTop = Height - 6;

            if (!progress && (lead.Length > 0 || tail.Length > 0))
            {
                TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Top;
                Size first = TextRenderer.MeasureText(g, lead, Font, new Size(int.MaxValue, Height), flags);
                TextRenderer.DrawText(g, lead, Font, new Rectangle(0, 0, Width, barTop), theme.Text, flags);
                TextRenderer.DrawText(g, tail, Font, new Rectangle(first.Width, 0, Math.Max(0, Width - first.Width), barTop), FillColor,
                                      flags | TextFormatFlags.EndEllipsis);
            }

            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (System.Drawing.Drawing2D.GraphicsPath p = Draw.Rounded(new RectangleF(0, barTop, Width - 0.5f, 6), 3))
            using (SolidBrush track = new SolidBrush(theme.Track)) g.FillPath(track, p);
            float w = (float)(Width * fraction);
            if (w >= 6)
                using (System.Drawing.Drawing2D.GraphicsPath p = Draw.Rounded(new RectangleF(0, barTop, w - 0.5f, 6), 3))
                using (SolidBrush fill = new SolidBrush(FillColor)) g.FillPath(fill, p);
        }
    }
}
