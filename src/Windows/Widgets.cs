using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>Shared drawing helpers so every hand-drawn control has the same corners, borders and fonts.</summary>
    static class Draw
    {
        public const int Radius = 6;

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Text(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags align)
        {
            TextRenderer.DrawText(g, text ?? "", font, r, color,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        /// <summary>Segoe MDL2 Assets ships with Windows 10 and 11; it holds the gear, chevron and close icons.</summary>
        public static Font Icons(float size)
        {
            return new Font("Segoe MDL2 Assets", size);
        }
    }

    /// <summary>Base for the hand-drawn controls: double-buffered, focusable, themed, with a hover flag.</summary>
    public abstract class Widget : Control
    {
        protected Theme theme = Theme.Light;
        protected bool hot;

        protected Widget()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
        }

        public virtual void SetTheme(Theme value)
        {
            theme = value;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected void ClearBack(Graphics g)
        {
            g.Clear(Parent != null ? Parent.BackColor : theme.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }
    }

    /// <summary>A row of buttons where exactly one is chosen, like "Auto | 4x | 8x | 10x".</summary>
    public class Segmented : Widget
    {
        string[] items = new string[0];
        int selected;
        int hover = -1;

        public event EventHandler SelectedChanged;

        public Segmented()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public void SetItems(string[] values, int index)
        {
            items = values ?? new string[0];
            selected = Math.Max(0, Math.Min(items.Length - 1, index));
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = Math.Max(0, Math.Min(items.Length - 1, value));
                if (v == selected) return;
                selected = v;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }

        Rectangle Cell(int i)
        {
            int w = Width - 1;
            int x0 = w * i / items.Length, x1 = w * (i + 1) / items.Length;
            return new Rectangle(x0, 0, x1 - x0, Height - 1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = -1;
            for (int i = 0; i < items.Length; i++) if (Cell(i).Contains(e.Location)) h = i;
            if (h != hover) { hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            for (int i = 0; i < items.Length; i++) if (Cell(i).Contains(e.Location)) SelectedIndex = i;
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) SelectedIndex = selected - 1;
            else if (e.KeyCode == Keys.Right) SelectedIndex = selected + 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            if (items.Length == 0) return;
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Draw.Rounded(outer, Draw.Radius))
            {
                using (SolidBrush fill = new SolidBrush(theme.Surface)) g.FillPath(fill, p);
                g.SetClip(p);
                for (int i = 0; i < items.Length; i++)
                {
                    Rectangle c = Cell(i);
                    if (i == selected)
                        using (SolidBrush b = new SolidBrush(Enabled ? theme.Primary : theme.Faint)) g.FillRectangle(b, c);
                    else if (i == hover && Enabled)
                        using (SolidBrush b = new SolidBrush(theme.Hover)) g.FillRectangle(b, c);
                    if (i > 0 && i != selected && i - 1 != selected)
                        using (Pen line = new Pen(theme.Border)) g.DrawLine(line, c.X, 4, c.X, Height - 5);
                }
                g.ResetClip();
                using (Pen border = new Pen(Focused ? theme.Muted : theme.Border)) g.DrawPath(border, p);
            }
            for (int i = 0; i < items.Length; i++)
            {
                Color color = i == selected ? theme.PrimaryText : (Enabled ? theme.Text : theme.Faint);
                using (Font f = new Font(Font, i == selected ? FontStyle.Bold : FontStyle.Regular))
                    Draw.Text(e.Graphics, items[i], f, color, Cell(i), TextFormatFlags.HorizontalCenter);
            }
        }
    }

    /// <summary>An on/off switch.</summary>
    public class Toggle : Widget
    {
        bool on;
        public event EventHandler CheckedChanged;

        public Toggle()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(36, 20);
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); Checked = !Checked; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            RectangleF track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float r = track.Height / 2;
            using (GraphicsPath p = Draw.Rounded(track, r))
            {
                Color fill = on ? (Enabled ? theme.Primary : theme.Faint) : theme.Track;
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (!on) using (Pen pen = new Pen(Focused || hot ? theme.Muted : theme.Border)) g.DrawPath(pen, p);
            }
            float knob = Height - 6;
            float x = on ? Width - knob - 3.5f : 3f;
            using (SolidBrush b = new SolidBrush(on ? theme.PrimaryText : (theme.Dark ? theme.Muted : Color.White)))
                g.FillEllipse(b, x, 3f, knob - 0.5f, knob - 0.5f);
            if (!on && !theme.Dark) using (Pen pen = new Pen(theme.Border)) g.DrawEllipse(pen, x, 3f, knob - 0.5f, knob - 0.5f);
        }
    }

    /// <summary>A field that shows the chosen item and opens a themed menu with the others.</summary>
    public class Picker : Widget
    {
        public readonly List<object> Items = new List<object>();
        int selected = -1;
        public event EventHandler SelectedIndexChanged;

        public Picker()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < 0 || value >= Items.Count ? -1 : value;
                if (v == selected) { Invalidate(); return; }
                selected = v;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; }
        }

        bool CanChoose
        {
            get { return Enabled && Items.Count > 1; }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            if (!CanChoose) return;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors(theme));
            menu.BackColor = theme.Surface;
            menu.ForeColor = theme.Text;
            menu.ShowImageMargin = false;
            for (int i = 0; i < Items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(Convert.ToString(Items[i]));
                item.ForeColor = theme.Text;
                item.Font = new Font(Font, i == selected ? FontStyle.Bold : FontStyle.Regular);
                item.Click += delegate { SelectedIndex = index; };
                menu.Items.Add(item);
            }
            menu.MinimumSize = new Size(Width, 0);
            menu.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Draw.Rounded(r, Draw.Radius))
            {
                using (SolidBrush b = new SolidBrush(hot && CanChoose ? theme.Hover : theme.Surface)) g.FillPath(b, p);
                using (Pen pen = new Pen(Focused ? theme.Muted : theme.Border)) g.DrawPath(pen, p);
            }
            string text = SelectedItem != null ? Convert.ToString(SelectedItem) : "";
            Draw.Text(g, text, Font, Enabled ? theme.Text : theme.Faint, new Rectangle(10, 0, Width - 40, Height), TextFormatFlags.Left);
            if (CanChoose)
                using (Font icons = Draw.Icons(8f))
                    Draw.Text(g, "", icons, theme.Muted, new Rectangle(Width - 30, 0, 22, Height), TextFormatFlags.HorizontalCenter);
        }

        class MenuColors : ProfessionalColorTable
        {
            readonly Theme t;
            public MenuColors(Theme theme) { t = theme; UseSystemColors = false; }
            public override Color ToolStripDropDownBackground { get { return t.Surface; } }
            public override Color MenuBorder { get { return t.Border; } }
            public override Color MenuItemBorder { get { return t.Hover; } }
            public override Color MenuItemSelected { get { return t.Hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return t.Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return t.Hover; } }
            public override Color ImageMarginGradientBegin { get { return t.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return t.Surface; } }
            public override Color ImageMarginGradientEnd { get { return t.Surface; } }
        }
    }

    /// <summary>A square button with one Segoe MDL2 icon (the gear, the close cross). Can show a "pressed" state.</summary>
    public class IconButton : Widget
    {
        public string Glyph = "";
        public float GlyphSize = 13f;
        public bool Pressed;
        public bool Outlined = true;

        public IconButton()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            RectangleF r = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            Color glyph = theme.Text;
            using (GraphicsPath p = Draw.Rounded(r, Draw.Radius))
            {
                if (Pressed)
                {
                    using (SolidBrush b = new SolidBrush(theme.Primary)) g.FillPath(b, p);
                    glyph = theme.PrimaryText;
                }
                else if (hot)
                {
                    using (SolidBrush b = new SolidBrush(theme.Hover)) g.FillPath(b, p);
                }
                if (Outlined && !Pressed)
                    using (Pen pen = new Pen(theme.Primary, 1.5f)) g.DrawPath(pen, p);
                else if (Focused && !Pressed)
                    using (Pen pen = new Pen(theme.Muted)) g.DrawPath(pen, p);
            }
            using (Font icons = Draw.Icons(GlyphSize))
                Draw.Text(g, Glyph, icons, Outlined || Pressed ? glyph : theme.Muted, new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>
    /// The one place for "what is going on": a coloured dot, a bold line and a quieter second line, an optional
    /// progress bar, and an optional link on the right (used for downloading the CD tool).
    /// </summary>
    public class StatusCard : Widget
    {
        public enum Kind { Neutral, Success, Danger }

        Kind kind = Kind.Neutral;
        string title = "", detail = "", action = "";
        double progress = -1;
        Rectangle actionRect;

        public event EventHandler ActionClicked;

        public StatusCard()
        {
            Cursor = Cursors.Default;
        }

        public void SetState(Kind k, string first, string second)
        {
            kind = k;
            title = first ?? "";
            detail = second ?? "";
            Invalidate();
        }

        /// <summary>0..1 shows a bar under the text; a negative value hides it.</summary>
        public double Progress
        {
            get { return progress; }
            set { progress = value; Invalidate(); }
        }

        public string Action
        {
            get { return action; }
            set { action = value ?? ""; Invalidate(); }
        }

        public string Title { get { return title; } }
        public string Detail { get { return detail; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = action.Length > 0 && actionRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (action.Length > 0 && actionRect.Contains(e.Location) && ActionClicked != null) ActionClicked(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            Color back = kind == Kind.Success ? theme.SuccessBack : kind == Kind.Danger ? theme.DangerBack : theme.NeutralBack;
            Color dot = kind == Kind.Success ? theme.Success : kind == Kind.Danger ? theme.Danger : theme.Faint;
            Color strong = kind == Kind.Success ? theme.Success : kind == Kind.Danger ? theme.Danger : theme.Text;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Draw.Rounded(r, Draw.Radius))
            {
                using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, p);
                if (kind == Kind.Neutral) using (Pen pen = new Pen(theme.Border)) g.DrawPath(pen, p);
            }

            bool bar = progress >= 0;
            int lineH = Font.Height + 2;
            int lines = detail.Length > 0 ? 2 : 1;
            // With a bar, the text and the bar below it are centred together, so the bar never covers the detail line.
            int block = lineH * lines + (bar ? 9 : 0);
            int textTop = (Height - block) / 2;
            int textLeft = bar ? 12 : 26;
            if (!bar) using (SolidBrush b = new SolidBrush(dot)) g.FillEllipse(b, 12, textTop + lineH / 2 - 4, 8, 8);

            actionRect = Rectangle.Empty;
            int right = Width - 12;
            if (action.Length > 0)
            {
                Size s = TextRenderer.MeasureText(action, Font);
                actionRect = new Rectangle(right - s.Width, 0, s.Width, Height);
                using (Font u = new Font(Font, FontStyle.Underline))
                    Draw.Text(g, action, u, theme.Accent, actionRect, TextFormatFlags.Right);
                right = actionRect.Left - 8;
            }

            using (Font bold = new Font(Font, FontStyle.Bold))
                Draw.Text(g, title, bold, strong, new Rectangle(textLeft, textTop, right - textLeft, lineH), TextFormatFlags.Left);
            if (detail.Length > 0)
                Draw.Text(g, detail, Font, theme.Muted, new Rectangle(textLeft, textTop + lineH, right - textLeft, lineH), TextFormatFlags.Left);

            if (bar)
            {
                RectangleF track = new RectangleF(12, textTop + lineH * lines + 4, Width - 24, 5);
                using (GraphicsPath p = Draw.Rounded(track, 2.5f))
                using (SolidBrush b = new SolidBrush(theme.Track)) g.FillPath(b, p);
                float w = (float)(track.Width * Math.Max(0, Math.Min(1, progress)));
                if (w > 5)
                    using (GraphicsPath p = Draw.Rounded(new RectangleF(track.X, track.Y, w, track.Height), 2.5f))
                    using (SolidBrush b = new SolidBrush(theme.Accent)) g.FillPath(b, p);
            }
        }
    }
}

namespace Platter.Windows
{
    /// <summary>A rounded push button: Primary is the filled Burn button, the others are outlined.</summary>
    public class RoundButton : Widget
    {
        public bool Primary;
        bool down;

        public RoundButton()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color text;
            using (GraphicsPath p = Draw.Rounded(r, Draw.Radius))
            {
                if (Primary)
                {
                    Color fill = theme.Primary;
                    if (hot || down) fill = theme.Dark ? Color.White : Color.FromArgb(60, 61, 66);
                    using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                    text = theme.PrimaryText;
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(down ? theme.Border : hot ? theme.Hover : theme.Back)) g.FillPath(b, p);
                    using (Pen pen = new Pen(Focused ? theme.Muted : theme.Border)) g.DrawPath(pen, p);
                    text = Enabled ? theme.Text : theme.Faint;
                }
                if (Focused && Primary)
                    using (Pen pen = new Pen(theme.Accent, 1.5f)) g.DrawPath(pen, p);
            }
            Draw.Text(g, Text, Font, text, new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>A single-line text box inside a rounded border.</summary>
    public class TextField : Widget
    {
        public readonly TextBox Box = new TextBox();

        public TextField()
        {
            Cursor = Cursors.IBeam;
            Box.BorderStyle = BorderStyle.None;
            Controls.Add(Box);
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
        }

        public override void SetTheme(Theme value)
        {
            base.SetTheme(value);
            Box.BackColor = theme.Surface;
            Box.ForeColor = theme.Text;
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Box.Focus(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Box.Font = Font;
            Box.SetBounds(9, (Height - Box.PreferredHeight) / 2 + 1, Width - 18, Box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            using (GraphicsPath p = Draw.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Draw.Radius))
            {
                using (SolidBrush b = new SolidBrush(theme.Surface)) g.FillPath(b, p);
                using (Pen pen = new Pen(Box.Focused ? theme.Muted : hot ? theme.Faint : theme.Border)) g.DrawPath(pen, p);
            }
        }
    }
}
