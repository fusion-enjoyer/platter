using System;
using System.Drawing;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// The editable track list: drag rows to reorder, drop files between rows, click × or press Delete to remove,
    /// double-click or F2 to rename, Alt+Up/Down to move.
    /// </summary>
    public class TrackList : ListView
    {
        const string RowFormat = "PlatterTrackRow";
        const int TitleColumn = 1;
        const int RemoveColumn = 3;

        readonly Panel marker = new Panel();
        readonly TextBox editor = new TextBox();
        int editing = -1;
        Album album;

        /// <summary>Raised after the user changed the list (order, removal, title).</summary>
        public event EventHandler Changed;
        /// <summary>Raised when files or folders are dropped on the list, with the row they should go before.</summary>
        public event Action<string[], int> FilesDropped;

        public TrackList()
        {
            View = View.Details;
            FullRowSelect = true;
            MultiSelect = false;
            HideSelection = false;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            ShowItemToolTips = true;
            AllowDrop = true;
            BorderStyle = BorderStyle.FixedSingle;
            DoubleBuffered = true;

            Columns.Add("#", 32, HorizontalAlignment.Right);
            Columns.Add("", 200);
            Columns.Add("", 56, HorizontalAlignment.Right);
            Columns.Add("", 26, HorizontalAlignment.Center);

            marker.BackColor = Color.FromArgb(232, 162, 58);
            marker.Height = 2;
            marker.Visible = false;
            Controls.Add(marker);

            editor.Visible = false;
            editor.BorderStyle = BorderStyle.FixedSingle;
            editor.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { EndEdit(true); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { EndEdit(false); e.SuppressKeyPress = true; }
            };
            editor.LostFocus += delegate { EndEdit(true); };
            Controls.Add(editor);

            Resize += delegate { FitColumns(); };
        }

        public void SetHeaders(string title, string time)
        {
            Columns[TitleColumn].Text = title;
            Columns[2].Text = time;
        }

        /// <summary>Shows the album's tracks; keeps the selection on the same row number when possible.</summary>
        public void Display(Album source)
        {
            album = source;
            int selected = SelectedIndices.Count > 0 ? SelectedIndices[0] : -1;
            BeginUpdate();
            Items.Clear();
            for (int i = 0; i < album.Tracks.Count; i++)
            {
                TrackInfo t = album.Tracks[i];
                ListViewItem item = new ListViewItem((i + 1).ToString());
                item.SubItems.Add(t.Title);
                item.SubItems.Add(t.Seconds / 60 + ":" + (t.Seconds % 60).ToString("00"));
                item.SubItems.Add("×");
                item.ToolTipText = t.FileName + (t.Artist.Length > 0 ? "\n" + t.Artist : "");
                item.UseItemStyleForSubItems = false;
                item.SubItems[0].ForeColor = Color.FromArgb(140, 142, 148);
                item.SubItems[2].ForeColor = Color.FromArgb(110, 112, 118);
                item.SubItems[RemoveColumn].ForeColor = Color.FromArgb(160, 162, 168);
                if (!t.Readable || !t.CdFormat) item.SubItems[TitleColumn].ForeColor = Color.FromArgb(183, 28, 28);
                Items.Add(item);
            }
            if (selected >= Items.Count) selected = Items.Count - 1;
            if (selected >= 0) { Items[selected].Selected = true; Items[selected].Focused = true; }
            EndUpdate();
            FitColumns();
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            foreach (ListViewItem item in Items) item.Selected = false;
            Items[index].Selected = true;
            Items[index].Focused = true;
            Items[index].EnsureVisible();
        }

        // The title column takes whatever width is left; ClientSize already excludes a visible scroll bar.
        void FitColumns()
        {
            int title = ClientSize.Width - Columns[0].Width - Columns[2].Width - Columns[RemoveColumn].Width;
            Columns[TitleColumn].Width = Math.Max(80, title);
        }

        void Changed2()
        {
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        // ----- remove and rename with the mouse -----

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            ListViewHitTestInfo hit = HitTest(e.Location);
            if (hit.Item == null || hit.SubItem == null || album == null) return;
            if (hit.Item.SubItems.IndexOf(hit.SubItem) == RemoveColumn)
            {
                album.Remove(hit.Item.Index);
                Changed2();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            ListViewHitTestInfo hit = HitTest(e.Location);
            if (hit.Item != null && hit.Item.SubItems.IndexOf(hit.SubItem) != RemoveColumn) BeginEdit(hit.Item.Index);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (album == null || SelectedIndices.Count == 0) return;
            int i = SelectedIndices[0];
            if (e.KeyCode == Keys.Delete)
            {
                album.Remove(i);
                Changed2();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                BeginEdit(i);
                e.Handled = true;
            }
            else if (e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
            {
                int to = e.KeyCode == Keys.Up ? i - 1 : i + 1;
                if (to >= 0 && to < album.Tracks.Count)
                {
                    album.Move(i, to);
                    Changed2();
                    Select(to);
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        void BeginEdit(int index)
        {
            if (album == null || index < 0 || index >= Items.Count) return;
            EndEdit(true);
            editing = index;
            Rectangle r = Items[index].SubItems[TitleColumn].Bounds;
            editor.SetBounds(r.Left, r.Top, Columns[TitleColumn].Width, r.Height);
            editor.Text = album.Tracks[index].Title;
            editor.Visible = true;
            editor.Focus();
            editor.SelectAll();
        }

        void EndEdit(bool keep)
        {
            if (editing < 0) return;
            int index = editing;
            editing = -1;
            editor.Visible = false;
            string text = editor.Text.Trim();
            if (keep && album != null && index < album.Tracks.Count && text.Length > 0 && text != album.Tracks[index].Title)
            {
                album.Tracks[index].Title = text;
                Changed2();
            }
        }

        // ----- drag to reorder, drop files between rows -----

        protected override void OnItemDrag(ItemDragEventArgs e)
        {
            base.OnItemDrag(e);
            ListViewItem item = e.Item as ListViewItem;
            if (item == null) return;
            DataObject data = new DataObject();
            data.SetData(RowFormat, item.Index);
            DoDragDrop(data, DragDropEffects.Move);
            marker.Visible = false;
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            UpdateDrag(e);
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            UpdateDrag(e);
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            marker.Visible = false;
        }

        void UpdateDrag(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(RowFormat)) e.Effect = DragDropEffects.Move;
            else if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else { e.Effect = DragDropEffects.None; return; }

            int before = DropIndex(PointToClient(new Point(e.X, e.Y)));
            int y;
            if (Items.Count == 0) y = 24;
            else if (before < Items.Count) y = GetItemRect(before).Top;
            else y = GetItemRect(Items.Count - 1).Bottom;
            marker.SetBounds(0, Math.Max(0, y - 1), ClientSize.Width, 2);
            marker.Visible = true;
            marker.BringToFront();

            // scroll when dragging near the edges
            Point p = PointToClient(new Point(e.X, e.Y));
            if (Items.Count > 0)
            {
                if (p.Y < 34 && TopItem != null && TopItem.Index > 0) Items[TopItem.Index - 1].EnsureVisible();
                else if (p.Y > ClientSize.Height - 12)
                {
                    ListViewItem last = GetItemAt(4, ClientSize.Height - 6);
                    if (last != null && last.Index + 1 < Items.Count) Items[last.Index + 1].EnsureVisible();
                }
            }
        }

        // The row an item dropped at this point should land before (Items.Count = at the end).
        int DropIndex(Point p)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = GetItemRect(i);
                if (p.Y < r.Top + r.Height / 2) return i;
            }
            return Items.Count;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            marker.Visible = false;
            int before = DropIndex(PointToClient(new Point(e.X, e.Y)));
            if (e.Data.GetDataPresent(RowFormat) && album != null)
            {
                int from = (int)e.Data.GetData(RowFormat);
                int to = before > from ? before - 1 : before;
                if (to != from)
                {
                    album.Move(from, to);
                    Changed2();
                    Select(to);
                }
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && FilesDropped != null) FilesDropped(paths, before);
            }
        }
    }
}
