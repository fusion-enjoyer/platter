using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// The editable track list, drawn by hand so it can animate. Drag a row and the others slide out of its way;
    /// drop files and a gap opens where they will land. Double-click a title or artist (or F2) to edit it,
    /// Tab moves to the next field, × or Delete removes a track, Alt+Up/Down moves the selected one.
    /// </summary>
    public class TrackList : Control
    {
        enum Column { None, Number, Title, Artist, Time, Trim, Remove }

        readonly Timer animation = new Timer();
        readonly TextBox editor = new TextBox();
        readonly ToolTip tip = new ToolTip();
        readonly Dictionary<TrackInfo, float> drawnY = new Dictionary<TrackInfo, float>();

        Album album;
        Theme theme = Theme.Light;
        string titleHeader = "Title", artistHeader = "Artist", timeHeader = "Time";
        int rowHeight = 26, headerHeight = 26;
        float scroll;
        int selected = -1, hover = -1;
        bool hoverRemove, hoverTrim;

        // dragging a row
        bool pressed;
        Point pressPoint;
        int pressIndex = -1;
        int dragIndex = -1;
        int dragMouseY, grabOffset;
        int dropSlot = -1;
        // files dragged in from outside
        int gapSlot = -1;
        // scrollbar
        bool draggingThumb;
        int thumbGrab;

        // editing
        int editRow = -1;
        Column editColumn = Column.None;

        public event EventHandler Changed;
        public event Action<string[], int> FilesDropped;
        /// <summary>Raised when the scissors of a row are clicked, with the row index.</summary>
        public event Action<int> TrimRequested;

        public TrackList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AllowDrop = true;
            animation.Interval = 15;
            animation.Tick += delegate { Animate(); };

            editor.Visible = false;
            editor.BorderStyle = BorderStyle.FixedSingle;
            editor.KeyDown += OnEditorKey;
            editor.LostFocus += delegate { EndEdit(true, false); };
            Controls.Add(editor);
        }

        // ---------- public ----------

        public void SetHeaders(string title, string artist, string time)
        {
            titleHeader = title;
            artistHeader = artist;
            timeHeader = time;
            Invalidate();
        }

        public void SetTheme(Theme value)
        {
            theme = value;
            editor.BackColor = theme.Surface;
            editor.ForeColor = theme.Text;
            Invalidate();
        }

        /// <summary>Shows the album's tracks. Rows that were already on screen glide to their new places.</summary>
        public void Display(Album source)
        {
            album = source;
            if (selected >= album.Tracks.Count) selected = album.Tracks.Count - 1;
            foreach (TrackInfo t in new List<TrackInfo>(drawnY.Keys))
                if (!album.Tracks.Contains(t)) drawnY.Remove(t);
            for (int i = 0; i < album.Tracks.Count; i++)
                if (!drawnY.ContainsKey(album.Tracks[i])) drawnY[album.Tracks[i]] = i * rowHeight;
            ClampScroll();
            animation.Start();
            Invalidate();
        }

        public void Select(int index)
        {
            if (album == null || index < 0 || index >= album.Tracks.Count) return;
            selected = index;
            EnsureVisible(index);
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            rowHeight = Font.Height + 10;
            headerHeight = rowHeight;
        }

        // ---------- layout ----------

        int Count
        {
            get { return album == null ? 0 : album.Tracks.Count; }
        }

        int ViewHeight
        {
            get { return Height - headerHeight - 2; }
        }

        bool HasScrollbar
        {
            get { return Count * rowHeight > ViewHeight; }
        }

        // x position and width of every column
        void Columns(out int number, out int title, out int titleW, out int artist, out int artistW, out int time, out int remove)
        {
            int right = Width - 1 - (HasScrollbar ? 10 : 0);
            number = 1;
            remove = right - 26;
            time = remove - 24 - 46; // the scissors sit between the time and the cross
            int flexible = time - (number + 30);
            titleW = (int)(flexible * 0.58);
            artistW = flexible - titleW;
            title = number + 30;
            artist = title + titleW;
        }

        // Where every row should be right now: its index, shifted around a dragged row or a gap for dropped files.
        float TargetY(int i)
        {
            int slot = i;
            if (dragIndex >= 0)
            {
                if (i == dragIndex) return dragMouseY - grabOffset + scroll - headerHeight - 1;
                slot = i < dragIndex ? i : i - 1;
                if (slot >= dropSlot) slot++;
            }
            else if (gapSlot >= 0 && i >= gapSlot)
            {
                slot = i + 1;
            }
            return slot * rowHeight;
        }

        void Animate()
        {
            if (album == null) { animation.Stop(); return; }
            bool moving = false;
            for (int i = 0; i < album.Tracks.Count; i++)
            {
                TrackInfo t = album.Tracks[i];
                float target = TargetY(i), y;
                if (!drawnY.TryGetValue(t, out y)) y = target;
                if (i == dragIndex) y = target;
                else if (Math.Abs(target - y) < 0.5f) y = target;
                else { y += (target - y) * 0.3f; moving = true; }
                drawnY[t] = y;
            }
            if (dragIndex >= 0) { AutoScroll(); moving = true; }
            Invalidate();
            if (!moving && gapSlot < 0) animation.Stop();
        }

        void AutoScroll()
        {
            int y = dragMouseY - headerHeight;
            float step = 0;
            if (y < 20) step = -Math.Min(14, 20 - y);
            else if (y > ViewHeight - 20) step = Math.Min(14, y - (ViewHeight - 20));
            if (step != 0)
            {
                scroll += step;
                ClampScroll();
                UpdateDropSlot();
            }
        }

        void ClampScroll()
        {
            float max = Math.Max(0, Count * rowHeight - ViewHeight);
            scroll = Math.Max(0, Math.Min(max, scroll));
        }

        void EnsureVisible(int i)
        {
            float top = i * rowHeight;
            if (top < scroll) scroll = top;
            else if (top + rowHeight > scroll + ViewHeight) scroll = top + rowHeight - ViewHeight;
            ClampScroll();
        }

        int RowAt(int y)
        {
            if (y < headerHeight + 1) return -1;
            int i = (int)((y - headerHeight - 1 + scroll) / rowHeight);
            return i >= 0 && i < Count ? i : -1;
        }

        // The slot (insert position) under a y coordinate, 0..Count.
        int SlotAt(int y, int count)
        {
            int slot = (int)Math.Floor((y - headerHeight - 1 + scroll + rowHeight / 2f) / rowHeight);
            return Math.Max(0, Math.Min(count, slot));
        }

        Column ColumnAt(int x)
        {
            int number, title, titleW, artist, artistW, time, remove;
            Columns(out number, out title, out titleW, out artist, out artistW, out time, out remove);
            if (x >= remove && x < remove + 26) return Column.Remove;
            if (x >= remove - 24 && x < remove) return Column.Trim;
            if (x >= time) return Column.Time;
            if (x >= artist) return Column.Artist;
            if (x >= title) return Column.Title;
            return Column.Number;
        }

        // ---------- painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : theme.Back);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int number, title, titleW, artist, artistW, time, remove;
            Columns(out number, out title, out titleW, out artist, out artistW, out time, out remove);

            using (GraphicsPath outline = Draw.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Draw.Radius))
            using (Font small = new Font(Font.FontFamily, Font.Size - 0.5f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush fill = new SolidBrush(theme.Surface)) g.FillPath(fill, outline);
                g.SmoothingMode = SmoothingMode.Default;

                // rows first; fills are clipped to the rounded box and the area under the header
                Region clip = new Region(outline);
                clip.Intersect(new Rectangle(1, headerHeight + 1, Width - 2, ViewHeight));
                g.Clip = clip;
                if (album != null)
                {
                    for (int i = 0; i < album.Tracks.Count; i++)
                        if (i != dragIndex) DrawRow(g, i, small, number, title, titleW, artist, artistW, time, remove, false);
                    if (gapSlot >= 0) DrawGap(g, gapSlot);
                    if (dragIndex >= 0) DrawRow(g, dragIndex, small, number, title, titleW, artist, artistW, time, remove, true);
                }

                // the header is painted last, over anything a scrolled row drew there (text ignores the clip)
                g.Clip = new Region(outline);
                using (SolidBrush fill = new SolidBrush(theme.Surface)) g.FillRectangle(fill, 0, 0, Width, headerHeight + 1);
                g.ResetClip();
                DrawText(g, "#", small, theme.Faint, new Rectangle(number, 0, 26, headerHeight), true);
                DrawText(g, titleHeader + Arrow(Column.Title), small, HeaderColor(Column.Title), new Rectangle(title + 6, 0, titleW - 8, headerHeight), false);
                DrawText(g, artistHeader + Arrow(Column.Artist), small, HeaderColor(Column.Artist), new Rectangle(artist + 6, 0, artistW - 8, headerHeight), false);
                DrawText(g, Arrow(Column.Time).Trim() + (sortColumn == Column.Time ? " " : "") + timeHeader, small, HeaderColor(Column.Time), new Rectangle(time - 14, 0, 54, headerHeight), true);
                using (Pen line = new Pen(theme.Border)) g.DrawLine(line, 1, headerHeight, Width - 2, headerHeight);
            }

            if (HasScrollbar) DrawScrollbar(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath outline = Draw.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Draw.Radius))
            using (Pen border = new Pen(Focused ? theme.Faint : theme.Border)) g.DrawPath(border, outline);
            g.SmoothingMode = SmoothingMode.Default;
        }

        // ---------- sorting by a column header ----------

        Column sortColumn = Column.None;
        bool sortDescending;
        Column hoverHeader = Column.None;

        /// <summary>Raised when a column header is clicked: "title", "artist" or "time", and whether descending.</summary>
        public event Action<string, bool> SortRequested;

        /// <summary>Forgets the sort arrow, for when the order was changed some other way.</summary>
        public void ClearSort()
        {
            sortColumn = Column.None;
            Invalidate();
        }

        string Arrow(Column c)
        {
            return sortColumn == c ? (sortDescending ? "  ▾" : "  ▴") : "";
        }

        Color HeaderColor(Column c)
        {
            if (sortColumn == c) return theme.Text;
            return hoverHeader == c ? theme.Muted : theme.Faint;
        }

        static bool Sortable(Column c)
        {
            return c == Column.Title || c == Column.Artist || c == Column.Time;
        }

        void SortBy(Column c)
        {
            sortDescending = sortColumn == c && !sortDescending;
            sortColumn = c;
            if (SortRequested != null)
                SortRequested(c == Column.Title ? "title" : c == Column.Artist ? "artist" : "time", sortDescending);
            Invalidate();
        }

        void DrawRow(Graphics g, int i, Font small, int number, int title, int titleW, int artist, int artistW, int time, int remove, bool floating)
        {
            TrackInfo t = album.Tracks[i];
            float y;
            if (!drawnY.TryGetValue(t, out y)) y = i * rowHeight;
            int top = (int)Math.Round(y - scroll) + headerHeight + 1;
            if (top > Height || top + rowHeight < headerHeight) return;
            Rectangle row = new Rectangle(1, top, Width - 2 - (HasScrollbar ? 10 : 0), rowHeight);

            if (floating)
            {
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(theme.Dark ? 120 : 40, 0, 0, 0)))
                    g.FillRectangle(shadow, row.X + 2, row.Y + 3, row.Width - 2, row.Height);
                using (SolidBrush fill = new SolidBrush(theme.Raised)) g.FillRectangle(fill, row);
                using (SolidBrush bar = new SolidBrush(theme.Accent)) g.FillRectangle(bar, row.X, row.Y, 3, row.Height);
            }
            else if (i == selected)
            {
                using (SolidBrush fill = new SolidBrush(theme.Selection)) g.FillRectangle(fill, row);
            }
            else if (i == hover && dragIndex < 0)
            {
                using (SolidBrush fill = new SolidBrush(theme.Hover)) g.FillRectangle(fill, row);
            }

            bool bad = !t.Readable || !t.Supported;
            Color text = i == selected && !floating ? theme.SelectionText : theme.Text;
            DrawText(g, (i + 1).ToString(), small, theme.Faint, new Rectangle(number, top, 26, rowHeight), true);
            DrawText(g, t.Title, Font, bad ? theme.Danger : text, new Rectangle(title + 6, top, titleW - 8, rowHeight), false);
            DrawText(g, t.Artist, Font, theme.Muted, new Rectangle(artist + 6, top, artistW - 8, rowHeight), false);
            DrawText(g, t.Seconds / 60 + ":" + (t.Seconds % 60).ToString("00"), small, t.Trimmed ? theme.Accent : theme.Muted, new Rectangle(time, top, 40, rowHeight), true);
            bool hotTrim = i == hover && hoverTrim && dragIndex < 0;
            using (Font icons = Draw.Icons(9f))
                DrawText(g, "\uE8C6", icons, hotTrim || t.Trimmed ? theme.Accent : theme.Faint, new Rectangle(remove - 24, top, 24, rowHeight), true, true); // scissors
            bool hot = i == hover && hoverRemove && dragIndex < 0;
            DrawText(g, "×", Font, hot ? theme.Danger : theme.Faint, new Rectangle(remove, top, 26, rowHeight), true, true);
        }

        void DrawGap(Graphics g, int slot)
        {
            int top = (int)(slot * rowHeight - scroll) + headerHeight + 1;
            Rectangle r = new Rectangle(6, top + 3, Width - 14 - (HasScrollbar ? 10 : 0), rowHeight - 6);
            using (Pen pen = new Pen(theme.Accent, 1.5f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawRectangle(pen, r);
            }
        }

        void DrawScrollbar(Graphics g)
        {
            Rectangle thumb = Thumb();
            using (SolidBrush track = new SolidBrush(theme.Surface)) g.FillRectangle(track, Width - 11, headerHeight + 1, 10, ViewHeight);
            using (SolidBrush brush = new SolidBrush(draggingThumb ? theme.Muted : theme.Border))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Pill(thumb)) g.FillPath(brush, p);
                g.SmoothingMode = SmoothingMode.Default;
            }
        }

        Rectangle Thumb()
        {
            float content = Math.Max(1, Count * rowHeight);
            int h = Math.Max(24, (int)(ViewHeight * ViewHeight / content));
            float max = Math.Max(1, content - ViewHeight);
            int y = headerHeight + 1 + (int)((ViewHeight - h) * (scroll / max));
            return new Rectangle(Width - 9, y + 2, 6, h - 4);
        }

        static GraphicsPath Pill(Rectangle r)
        {
            GraphicsPath p = new GraphicsPath();
            int d = r.Width;
            p.AddArc(r.X, r.Y, d, d, 180, 180);
            p.AddArc(r.X, r.Bottom - d, d, d, 0, 180);
            p.CloseFigure();
            return p;
        }

        static void DrawText(Graphics g, string text, Font font, Color color, Rectangle r, bool rightOrCenter, bool center = false)
        {
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (center) flags |= TextFormatFlags.HorizontalCenter;
            else if (rightOrCenter) flags |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, text ?? "", font, r, color, flags);
        }

        // ---------- mouse ----------

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            EndEdit(true, false);
            if (e.Button != MouseButtons.Left) return;
            if (HasScrollbar && e.X >= Width - 11 && e.Y > headerHeight)
            {
                Rectangle thumb = Thumb();
                if (e.Y >= thumb.Top && e.Y <= thumb.Bottom) { draggingThumb = true; thumbGrab = e.Y - thumb.Top; }
                else { scroll += e.Y < thumb.Top ? -ViewHeight : ViewHeight; ClampScroll(); }
                Invalidate();
                return;
            }
            if (e.Y <= headerHeight)
            {
                Column c = ColumnAt(e.X);
                if (Sortable(c) && Count > 1) SortBy(c);
                return;
            }
            int i = RowAt(e.Y);
            if (i < 0) return;
            selected = i;
            pressed = true;
            pressPoint = e.Location;
            pressIndex = i;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingThumb)
            {
                Rectangle thumb = Thumb();
                float track = ViewHeight - (thumb.Height + 4);
                float content = Count * rowHeight - ViewHeight;
                scroll = (e.Y - thumbGrab - headerHeight - 1) / Math.Max(1f, track) * content;
                ClampScroll();
                Invalidate();
                return;
            }
            if (pressed && dragIndex < 0 && (Math.Abs(e.Y - pressPoint.Y) > 4 || Math.Abs(e.X - pressPoint.X) > 8))
            {
                dragIndex = pressIndex;
                float y;
                drawnY.TryGetValue(album.Tracks[dragIndex], out y);
                grabOffset = pressPoint.Y - ((int)Math.Round(y - scroll) + headerHeight + 1);
                Cursor = Cursors.SizeNS;
            }
            if (dragIndex >= 0)
            {
                dragMouseY = Math.Max(headerHeight - rowHeight / 2, Math.Min(Height + rowHeight / 2, e.Y));
                UpdateDropSlot();
                animation.Start();
                return;
            }

            Column header = e.Y <= headerHeight && Sortable(ColumnAt(e.X)) ? ColumnAt(e.X) : Column.None;
            if (header != hoverHeader)
            {
                hoverHeader = header;
                Cursor = header != Column.None ? Cursors.Hand : Cursors.Default;
                tip.SetToolTip(this, header != Column.None ? L.S("Sort by this column; click again to reverse", "Bu sütuna göre sırala; tekrar tıklayınca tersine çevirir") : "");
                Invalidate();
                if (header != Column.None) return;
            }
            if (header != Column.None) return;

            int row = RowAt(e.Y);
            bool remove = row >= 0 && ColumnAt(e.X) == Column.Remove;
            bool trim = row >= 0 && ColumnAt(e.X) == Column.Trim;
            if (row != hover || remove != hoverRemove || trim != hoverTrim)
            {
                hover = row;
                hoverRemove = remove;
                hoverTrim = trim;
                Cursor = remove || trim ? Cursors.Hand : Cursors.Default;
                string text = row < 0 ? "" : remove ? L.S("Remove", "Çıkar") : trim ? L.S("Trim", "Kes") : album.Tracks[row].FileName;
                tip.SetToolTip(this, text);
                Invalidate();
            }
        }

        void UpdateDropSlot()
        {
            int slot = SlotAt(dragMouseY - grabOffset + rowHeight / 2, Count - 1);
            if (slot != dropSlot) { dropSlot = slot; animation.Start(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (draggingThumb) { draggingThumb = false; Invalidate(); return; }
            if (dragIndex >= 0)
            {
                int from = dragIndex, to = Math.Max(0, Math.Min(Count - 1, dropSlot));
                dragIndex = -1;
                dropSlot = -1;
                Cursor = Cursors.Default;
                if (to != from)
                {
                    album.Move(from, to);
                    sortColumn = Column.None; // a hand-made order has no sort arrow
                    selected = to;
                    RaiseChanged();
                }
                animation.Start();
            }
            else if (pressed && pressIndex >= 0 && RowAt(e.Y) == pressIndex && ColumnAt(e.X) == Column.Remove)
            {
                album.Remove(pressIndex);
                RaiseChanged();
            }
            else if (pressed && pressIndex >= 0 && RowAt(e.Y) == pressIndex && ColumnAt(e.X) == Column.Trim)
            {
                if (TrimRequested != null) TrimRequested(pressIndex);
            }
            pressed = false;
            pressIndex = -1;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1 || hoverHeader != Column.None) { hover = -1; hoverRemove = false; hoverTrim = false; hoverHeader = Column.None; Invalidate(); }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int row = RowAt(e.Y);
            Column c = ColumnAt(e.X);
            if (row >= 0 && (c == Column.Title || c == Column.Artist)) BeginEdit(row, c);
            else if (row >= 0 && c != Column.Remove && c != Column.Trim) BeginEdit(row, Column.Title);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            EndEdit(true, false);
            scroll -= e.Delta / 120f * rowHeight * 3;
            ClampScroll();
            Invalidate();
        }

        // ---------- keyboard ----------

        protected override bool IsInputKey(Keys key)
        {
            Keys k = key & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (album == null || Count == 0) return;
            if (selected < 0) selected = 0;
            if (e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
            {
                int to = e.KeyCode == Keys.Up ? selected - 1 : selected + 1;
                if (to >= 0 && to < Count)
                {
                    album.Move(selected, to);
                    sortColumn = Column.None;
                    selected = to;
                    EnsureVisible(to);
                    RaiseChanged();
                }
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                Select(Math.Max(0, Math.Min(Count - 1, selected + (e.KeyCode == Keys.Up ? -1 : 1))));
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                album.Remove(selected);
                RaiseChanged();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2 || e.KeyCode == Keys.Enter)
            {
                BeginEdit(selected, Column.Title);
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        // ---------- editing ----------

        void BeginEdit(int row, Column column)
        {
            if (album == null || row < 0 || row >= Count) return;
            EndEdit(true, false);
            selected = row;
            EnsureVisible(row);
            int number, title, titleW, artist, artistW, time, remove;
            Columns(out number, out title, out titleW, out artist, out artistW, out time, out remove);
            int top = (int)Math.Round(row * rowHeight - scroll) + headerHeight + 1;
            int x = column == Column.Artist ? artist + 2 : title + 2;
            int w = column == Column.Artist ? artistW - 4 : titleW - 4;
            editRow = row;
            editColumn = column;
            editor.Font = Font;
            editor.SetBounds(x, top + (rowHeight - editor.PreferredHeight) / 2, w, editor.PreferredHeight);
            editor.Text = column == Column.Artist ? album.Tracks[row].Artist : album.Tracks[row].Title;
            editor.Visible = true;
            editor.Focus();
            editor.SelectAll();
            Invalidate();
        }

        void OnEditorKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { EndEdit(true, false); Focus(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { EndEdit(false, false); Focus(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Tab) { EndEdit(true, !e.Shift); e.SuppressKeyPress = true; }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (editor.Visible && (keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)))
            {
                EndEdit(true, keyData == Keys.Tab);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        // Keeps or drops the edit; with moveOn, opens the next field (title, then artist, then the next row's title).
        void EndEdit(bool keep, bool moveOn)
        {
            if (editRow < 0) return;
            int row = editRow;
            Column column = editColumn;
            editRow = -1;
            editColumn = Column.None;
            editor.Visible = false;
            if (keep && album != null && row < Count)
            {
                string text = editor.Text.Trim();
                TrackInfo t = album.Tracks[row];
                bool changed = false;
                if (column == Column.Title && text.Length > 0 && text != t.Title) { t.Title = text; changed = true; }
                if (column == Column.Artist && text != t.Artist) { t.Artist = text; changed = true; }
                if (changed) RaiseChanged();
            }
            if (moveOn && album != null)
            {
                if (column == Column.Title) BeginEdit(row, Column.Artist);
                else if (row + 1 < Count) BeginEdit(row + 1, Column.Title);
            }
            Invalidate();
        }

        void RaiseChanged()
        {
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        // ---------- files dropped from outside ----------

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            OnDragOver(e);
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.None; return; }
            e.Effect = DragDropEffects.Copy;
            int slot = SlotAt(PointToClient(new Point(e.X, e.Y)).Y, Count);
            if (slot != gapSlot) { gapSlot = slot; animation.Start(); }
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            gapSlot = -1;
            animation.Start();
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            int slot = gapSlot >= 0 ? gapSlot : Count;
            gapSlot = -1;
            animation.Start();
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null && FilesDropped != null) FilesDropped(paths, slot);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { animation.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
