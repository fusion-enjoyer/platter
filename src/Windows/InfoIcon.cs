using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>A small circled "i". Hovering it (or the setting it belongs to) shows what the setting does.</summary>
    public class InfoIcon : Control
    {
        Theme theme = Theme.Light;
        bool hot;

        public InfoIcon()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(16, 16);
            Cursor = Cursors.Help;
        }

        public void SetTheme(Theme value)
        {
            theme = value;
            BackColor = Color.Transparent;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color color = hot ? theme.Accent : theme.Faint;
            int d = Math.Min(Width, Height) - 2;
            using (Pen pen = new Pen(color, 1.2f)) g.DrawEllipse(pen, 1, 1, d - 1, d - 1);
            using (SolidBrush brush = new SolidBrush(color))
            {
                float cx = 1 + (d - 1) / 2f;
                g.FillEllipse(brush, cx - 1f, 4f, 2f, 2f);           // the dot
                g.FillRectangle(brush, cx - 0.9f, 7f, 1.8f, d - 9.5f); // the stem
            }
        }
    }
}
