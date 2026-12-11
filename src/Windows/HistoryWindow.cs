using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// The burn history: every burned disc with its date and time on the left; the one picked shows its tracks, in
    /// disc order with their artists, on the right. Its list can be loaded again, or it can be removed.
    /// </summary>
    public class HistoryWindow : Form
    {
        readonly Theme theme;
        readonly string file;
        readonly List<BurnRecord> records;
        readonly RowList discs = new RowList();
        readonly RowList tracks = new RowList();
        readonly RoundButton loadButton = new RoundButton();
        readonly RoundButton removeButton = new RoundButton();
        readonly Font bold;
        readonly Font small;
        readonly Font heading;

        /// <summary>The disc whose list the person wants back in the main window; set when the window closes with OK.</summary>
        public BurnRecord ToLoad;

        const int LeftWidth = 280;

        public HistoryWindow(Theme t, string historyFile)
        {
            theme = t;
            file = historyFile;
            records = BurnHistory.Load(file);

            Text = L.S("Burn history", "Yazdırma geçmişi");
            Font = new Font("Segoe UI", 9.5f);
            bold = new Font(Font, FontStyle.Bold);
            small = new Font(Font.FontFamily, Font.Size - 0.5f);
            heading = new Font("Segoe UI", 12f, FontStyle.Bold);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = t.Back;
            ForeColor = t.Text;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(760, 480);

            discs.SetBounds(20, 52, LeftWidth - 20, 408);
            discs.RowHeight = 50;
            discs.Count = records.Count;
            discs.DrawRow = DrawDisc;
            discs.SelectedChanged += delegate { ShowDisc(); };
            discs.Activated += delegate { LoadList(); };

            tracks.SetBounds(LeftWidth + 20, 104, 440, 316);
            tracks.RowHeight = 28;
            tracks.Selectable = false;
            tracks.DrawRow = DrawTrack;

            loadButton.SetBounds(LeftWidth + 20, 430, 216, 30);
            loadButton.Primary = true;
            loadButton.Text = L.S("Load this list again", "Bu listeyi geri yükle");
            loadButton.Click += delegate { LoadList(); };
            removeButton.SetBounds(LeftWidth + 244, 430, 216, 30);
            removeButton.Text = L.S("Remove from history", "Geçmişten sil");
            removeButton.Click += delegate { Remove(); };
            foreach (Widget w in new Widget[] { discs, tracks, loadButton, removeButton }) w.SetTheme(t);
            loadButton.Font = removeButton.Font = new Font("Segoe UI", 9f);

            Controls.AddRange(new Control[] { discs, tracks, loadButton, removeButton });
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.Delete && discs.Focused) Remove();
            };
            HandleCreated += delegate { Theme.TitleBar(this, theme.Dark); };
            Shown += delegate { discs.Focus(); };
            FormClosed += delegate { bold.Dispose(); small.Dispose(); heading.Dispose(); };

            if (records.Count > 0) discs.SelectedIndex = 0;
            ShowDisc();
        }

        BurnRecord Selected
        {
            get { return discs.SelectedIndex >= 0 && discs.SelectedIndex < records.Count ? records[discs.SelectedIndex] : null; }
        }

        void ShowDisc()
        {
            BurnRecord r = Selected;
            bool any = records.Count > 0;
            discs.Visible = any;
            foreach (Control c in new Control[] { tracks, loadButton, removeButton }) c.Visible = r != null;
            tracks.Count = r != null ? r.Tracks.Count : 0;
            tracks.ScrollToTop();
            Invalidate();
        }

        void LoadList()
        {
            if (Selected == null) return;
            ToLoad = Selected;
            DialogResult = DialogResult.OK;
            Close();
        }

        void Remove()
        {
            BurnRecord r = Selected;
            if (r == null) return;
            string question = string.Format(L.S("Remove \"{0}\" ({1}) from the history? The disc and your files are not touched.",
                                                "\"{0}\" ({1}) geçmişten silinsin mi? Disk ve dosyaların etkilenmez."),
                                            DiscName(r), When(r.When));
            if (MessageBox.Show(this, question, "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            int index = discs.SelectedIndex;
            records.RemoveAt(index);
            if (!BurnHistory.Save(file, records))
                MessageBox.Show(this, L.S("Couldn't save the history.", "Geçmiş kaydedilemedi."), "Platter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            discs.Count = records.Count;
            discs.SelectedIndex = Math.Min(index, records.Count - 1);
            ShowDisc();
        }

        public static string DiscName(BurnRecord r)
        {
            return r.Title.Trim().Length > 0 ? r.Title : L.S("Untitled disc", "Adsız disk");
        }

        /// <summary>"11 Dec 2026, 15:30" or "11 Ara 2026, 15:30".</summary>
        public static string When(DateTime when)
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(L.Turkish ? "tr-TR" : "en-GB");
            return when.ToString("d MMM yyyy, HH:mm", culture);
        }

        static string Time(int seconds)
        {
            return seconds / 60 + ":" + (seconds % 60).ToString("00");
        }

        static string Result(BurnRecord r)
        {
            if (r.Result == "verified") return L.S("verified", "doğrulandı");
            if (r.Result == "mismatch") return L.S("verify found differences", "doğrulamada fark çıktı");
            return L.S("not verified", "doğrulanmadı");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Draw.Text(g, L.S("Burned discs", "Yazılan diskler"), bold, theme.Text, new Rectangle(20, 16, LeftWidth - 20, 28), TextFormatFlags.Left);
            if (records.Count == 0)
            {
                TextRenderer.DrawText(g, L.S("No discs burned yet. Every disc you burn shows up here with its date, time and track list.",
                                             "Henüz yazılmış disk yok. Yazdığın her disk tarihi, saati ve şarkı listesiyle burada görünür."),
                                      Font, new Rectangle(20, 52, ClientSize.Width - 40, 60), theme.Muted,
                                      TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }
            using (Pen line = new Pen(theme.Border)) g.DrawLine(line, LeftWidth, 16, LeftWidth, ClientSize.Height - 16);
            BurnRecord r = Selected;
            if (r == null) return;
            int x = LeftWidth + 20, w = ClientSize.Width - x - 20;
            Draw.Text(g, DiscName(r), heading, theme.Text, new Rectangle(x, 14, w, 30), TextFormatFlags.Left);
            string artist = r.Artist.Trim().Length > 0 ? r.Artist + "  ·  " : "";
            Draw.Text(g, artist + When(r.When), Font, theme.Muted, new Rectangle(x, 44, w, 22), TextFormatFlags.Left);
            string gap = r.GapSeconds > 0
                ? string.Format(L.S("{0} s between tracks", "parçalar arası {0} sn"), r.GapSeconds)
                : L.S("no pause between tracks", "parçalar arası boşluksuz");
            string facts = string.Format(L.S(r.Tracks.Count == 1 ? "{0} track" : "{0} tracks", "{0} parça"), r.Tracks.Count)
                + "  ·  " + Time(r.TotalSeconds) + "  ·  " + gap + "  ·  " + Result(r);
            Draw.Text(g, facts, small, r.Result == "mismatch" ? theme.Danger : theme.Faint, new Rectangle(x, 66, w, 22), TextFormatFlags.Left);
        }

        void DrawDisc(Graphics g, int i, Rectangle row, bool selected, bool hot)
        {
            BurnRecord r = records[i];
            Color text = selected ? theme.SelectionText : theme.Text;
            Draw.Text(g, DiscName(r), bold, text, new Rectangle(row.X + 12, row.Y + 5, row.Width - 20, 22), TextFormatFlags.Left);
            string line = When(r.When) + "  ·  " + string.Format(L.S(r.Tracks.Count == 1 ? "{0} track" : "{0} tracks", "{0} parça"), r.Tracks.Count);
            Draw.Text(g, line, small, selected ? theme.SelectionText : theme.Muted, new Rectangle(row.X + 12, row.Y + 25, row.Width - 20, 20), TextFormatFlags.Left);
        }

        void DrawTrack(Graphics g, int i, Rectangle row, bool selected, bool hot)
        {
            BurnRecord r = Selected;
            if (r == null || i >= r.Tracks.Count) return;
            BurnedTrack t = r.Tracks[i];
            int number = row.X + 4, title = row.X + 36, time = row.Right - 52;
            int artist = title + (time - title) * 58 / 100;
            Draw.Text(g, (i + 1).ToString(), small, theme.Faint, new Rectangle(number, row.Y, 26, row.Height), TextFormatFlags.Right);
            Draw.Text(g, t.Title, Font, theme.Text, new Rectangle(title, row.Y, artist - title - 8, row.Height), TextFormatFlags.Left);
            Draw.Text(g, t.Artist, Font, theme.Muted, new Rectangle(artist, row.Y, time - artist - 4, row.Height), TextFormatFlags.Left);
            Draw.Text(g, Time(t.Seconds), small, theme.Muted, new Rectangle(time, row.Y, 44, row.Height), TextFormatFlags.Right);
        }
    }

    /// <summary>A rounded, scrollable list whose rows the owner draws; optionally one row can be selected.</summary>
    public class RowList : Widget
    {
        public delegate void RowPainter(Graphics g, int index, Rectangle row, bool selected, bool hot);

        public RowPainter DrawRow;
        public int RowHeight = 28;
        public bool Selectable = true;
        public event EventHandler SelectedChanged;
        /// <summary>Double-click or Enter on a row.</summary>
        public event EventHandler Activated;

        int count;
        int selected = -1;
        int hotRow = -1;
        float scroll;
        bool draggingThumb;
        int thumbGrab;

        public RowList()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Default;
        }

        public int Count
        {
            get { return count; }
            set
            {
                count = Math.Max(0, value);
                if (selected >= count) selected = count - 1;
                ClampScroll();
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = Math.Max(-1, Math.Min(count - 1, value));
                if (v == selected) return;
                selected = v;
                ShowRow(v);
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }

        public void ScrollToTop()
        {
            scroll = 0;
            Invalidate();
        }

        int ViewHeight { get { return Height - 2; } }
        bool HasScrollbar { get { return count * RowHeight > ViewHeight; } }

        void ClampScroll()
        {
            float max = Math.Max(0, count * RowHeight - ViewHeight);
            scroll = Math.Max(0, Math.Min(max, scroll));
        }

        void ShowRow(int i)
        {
            if (i < 0) return;
            float top = i * RowHeight;
            if (top < scroll) scroll = top;
            else if (top + RowHeight > scroll + ViewHeight) scroll = top + RowHeight - ViewHeight;
            ClampScroll();
        }

        int RowAt(int y)
        {
            int i = (int)((y - 1 + scroll) / RowHeight);
            return i >= 0 && i < count ? i : -1;
        }

        Rectangle Thumb()
        {
            float content = Math.Max(1, count * RowHeight);
            int h = Math.Max(24, (int)(ViewHeight * ViewHeight / content));
            float max = Math.Max(1, content - ViewHeight);
            int y = 1 + (int)((ViewHeight - h) * (scroll / max));
            return new Rectangle(Width - 9, y + 2, 6, h - 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : theme.Back);
            using (GraphicsPath outline = Draw.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Draw.Radius))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush fill = new SolidBrush(theme.Surface)) g.FillPath(fill, outline);
                g.SmoothingMode = SmoothingMode.Default;
                g.Clip = new Region(outline);
                int width = Width - 2 - (HasScrollbar ? 10 : 0);
                int first = Math.Max(0, (int)(scroll / RowHeight));
                for (int i = first; i < count; i++)
                {
                    int top = (int)Math.Round(i * RowHeight - scroll) + 1;
                    if (top > Height) break;
                    Rectangle row = new Rectangle(1, top, width, RowHeight);
                    bool isSelected = Selectable && i == selected;
                    bool isHot = Selectable && i == hotRow;
                    if (isSelected || isHot)
                        using (SolidBrush b = new SolidBrush(isSelected ? theme.Selection : theme.Hover)) g.FillRectangle(b, row);
                    else if (i > first || top > 1)
                        using (Pen line = new Pen(theme.Hover)) g.DrawLine(line, row.X + 8, row.Y, row.Right - 8, row.Y);
                    if (DrawRow != null) DrawRow(g, i, row, isSelected, isHot);
                }
                g.ResetClip();
                if (HasScrollbar)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle thumb = Thumb();
                    using (SolidBrush b = new SolidBrush(draggingThumb ? theme.Muted : theme.Border))
                    using (GraphicsPath p = Draw.Rounded(thumb, 3)) g.FillPath(b, p);
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen border = new Pen(Focused && Selectable ? theme.Faint : theme.Border)) g.DrawPath(border, outline);
                g.SmoothingMode = SmoothingMode.Default;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            if (HasScrollbar && e.X >= Width - 11)
            {
                Rectangle thumb = Thumb();
                if (e.Y >= thumb.Top && e.Y <= thumb.Bottom) { draggingThumb = true; thumbGrab = e.Y - thumb.Top; }
                else { scroll += e.Y < thumb.Top ? -ViewHeight : ViewHeight; ClampScroll(); }
                Invalidate();
                return;
            }
            int i = RowAt(e.Y);
            if (Selectable && i >= 0) SelectedIndex = i;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingThumb)
            {
                Rectangle thumb = Thumb();
                float track = ViewHeight - (thumb.Height + 4);
                float content = count * RowHeight - ViewHeight;
                scroll = (e.Y - thumbGrab - 1) / Math.Max(1f, track) * content;
                ClampScroll();
                Invalidate();
                return;
            }
            int row = HasScrollbar && e.X >= Width - 11 ? -1 : RowAt(e.Y);
            if (row != hotRow)
            {
                hotRow = row;
                Cursor = Selectable && row >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (draggingThumb) { draggingThumb = false; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hotRow = -1;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (Selectable && RowAt(e.Y) >= 0 && Activated != null) Activated(this, EventArgs.Empty);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll -= e.Delta / 120f * Math.Min(RowHeight * 3, Math.Max(RowHeight, ViewHeight - RowHeight));
            ClampScroll();
            Invalidate();
        }

        protected override bool IsInputKey(Keys key)
        {
            Keys k = key & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Selectable || count == 0) return;
            int page = Math.Max(1, ViewHeight / RowHeight - 1);
            switch (e.KeyCode)
            {
                case Keys.Up: SelectedIndex = Math.Max(0, selected - 1); break;
                case Keys.Down: SelectedIndex = selected + 1; break;
                case Keys.PageUp: SelectedIndex = Math.Max(0, selected - page); break;
                case Keys.PageDown: SelectedIndex = selected + page; break;
                case Keys.Home: SelectedIndex = 0; break;
                case Keys.End: SelectedIndex = count - 1; break;
                case Keys.Enter: if (selected >= 0 && Activated != null) Activated(this, EventArgs.Empty); break;
                default: return;
            }
            e.Handled = true;
        }
    }
}
