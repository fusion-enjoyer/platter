using System;
using System.Drawing;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>A thin bar showing how much of the disc the album fills; red when it doesn't fit.</summary>
    public class CapacityBar : Control
    {
        double fraction;
        bool over;

        public CapacityBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetValue(double used, bool overflow)
        {
            fraction = Math.Max(0, Math.Min(1, used));
            over = overflow;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.FromArgb(232, 233, 236));
            Color fill = over ? Color.FromArgb(198, 40, 40) : fraction > 0.97 ? Color.FromArgb(232, 162, 58) : Color.FromArgb(46, 125, 50);
            using (SolidBrush brush = new SolidBrush(fill))
                e.Graphics.FillRectangle(brush, 0, 0, (int)(Width * fraction), Height);
        }
    }
}
