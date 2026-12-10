using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>The big drop target: a dashed box with an icon, a title and a subtitle.</summary>
    public class DropPanel : Panel
    {
        public string Title = "";
        public string Subtitle = "";
        public Image Icon;
        public bool Hot;

        public DropPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent.BackColor);

            Rectangle box = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Rounded(box, 12))
            {
                if (Hot)
                {
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(24, 232, 162, 58))) g.FillPath(fill, path);
                }
                using (Pen pen = new Pen(Hot ? Color.FromArgb(232, 162, 58) : Color.FromArgb(170, 170, 176), 1.5f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    g.DrawPath(pen, path);
                }
            }

            int top = Math.Max(22, (Height - (Icon != null ? 104 : 50)) / 2); // centre the content vertically
            if (Icon != null)
            {
                g.DrawImage(Icon, (Width - 44) / 2, top, 44, 44);
                top += 54;
            }

            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.Trimming = StringTrimming.EllipsisCharacter;
            center.FormatFlags = StringFormatFlags.NoWrap;
            using (Font big = new Font(Font.FontFamily, 12f, FontStyle.Bold))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(32, 33, 36)))
            using (SolidBrush grey = new SolidBrush(Color.FromArgb(110, 112, 118)))
            {
                g.DrawString(Title, big, dark, new RectangleF(12, top, Width - 24, 26), center);
                g.DrawString(Subtitle, Font, grey, new RectangleF(12, top + 28, Width - 24, 22), center);
            }
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
