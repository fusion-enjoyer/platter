using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Platter.Windows
{
    /// <summary>A small window listing what the keyboard and mouse can do. Opens with F1; Esc or a click closes it.</summary>
    public class ShortcutsWindow : Form
    {
        class Row
        {
            public string Keys, Text;
            public bool Heading;
        }

        readonly List<Row> rows = new List<Row>();
        readonly Theme theme;

        public ShortcutsWindow(Theme t)
        {
            theme = t;
            Text = L.S("Shortcuts", "Kısayollar");
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = t.Back;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;

            Heading(L.S("Track list", "Parça listesi"));
            Add(L.S("Drag a row", "Satırı sürükle"), L.S("Move it; the others make room", "Taşır; diğerleri yer açar"));
            Add("Alt + ↑ / ↓", L.S("Move the selected track up or down", "Seçili şarkıyı yukarı ya da aşağı taşır"));
            Add(L.S("Double-click", "Çift tık"), L.S("Edit the title or the artist", "Şarkı adını ya da sanatçıyı düzenler"));
            Add("F2 / Enter", L.S("Edit the selected title", "Seçili şarkının adını düzenler"));
            Add("Tab", L.S("While editing: on to the next field", "Düzenlerken: sonraki alana geçer"));
            Add("Delete", L.S("Remove the selected track", "Seçili şarkıyı çıkarır"));
            Add(L.S("Click a header", "Başlığa tıkla"), L.S("Sort by that column; again to reverse", "O sütuna göre sıralar; tekrar tıklayınca ters"));
            Add(L.S("Drop files", "Dosya bırak"), L.S("Add them where the gap opens", "Boşluğun açıldığı yere ekler"));

            Heading(L.S("Trim panel", "Kesme paneli"));
            Add(L.S("Mouse wheel", "Fare tekerleği"), L.S("Zoom in and out around the pointer", "İmlecin olduğu yere yakınlaştırır, uzaklaştırır"));
            Add(L.S("Shift + wheel", "Shift + tekerlek"), L.S("Move sideways when zoomed in", "Yakınken yana kaydırır"));
            Add(L.S("Double-click", "Çift tık"), L.S("Show the whole track again", "Şarkının tamamını yeniden gösterir"));
            Add(L.S("Drag a handle", "Tutamağı sürükle"), L.S("Set where the track starts or ends", "Şarkının başladığı ya da bittiği yeri seçer"));
            Add("Enter", L.S("In a time box: use the typed time", "Süre kutusunda: yazılan süreyi uygular"));

            Heading(L.S("Burn history", "Yazdırma geçmişi"));
            Add(L.S("Double-click / Enter", "Çift tık / Enter"), L.S("Load that disc's list again", "O diskin listesini geri yükler"));
            Add("Delete", L.S("Remove the disc from the history", "Diski geçmişten siler"));

            Heading(L.S("Anywhere", "Her yerde"));
            Add("Ctrl + O", L.S("Add music files", "Müzik dosyası ekler"));
            Add("Ctrl + H", L.S("Show the burn history", "Yazdırma geçmişini gösterir"));
            Add("F1", L.S("Show this list", "Bu listeyi gösterir"));
            Add("Esc", L.S("Close this list", "Bu listeyi kapatır"));

            int height = 20;
            foreach (Row r in rows) height += r.Heading ? 34 : 28;
            ClientSize = new Size(460, height + 16);

            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.F1) Close(); };
            Click += delegate { Close(); };
            HandleCreated += delegate { Theme.TitleBar(this, theme.Dark); };
        }

        void Heading(string text)
        {
            Row r = new Row();
            r.Text = text;
            r.Heading = true;
            rows.Add(r);
        }

        void Add(string keys, string text)
        {
            Row r = new Row();
            r.Keys = keys;
            r.Text = text;
            rows.Add(r);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int y = 16;
            using (Font bold = new Font(Font, FontStyle.Bold))
            using (Font small = new Font(Font.FontFamily, Font.Size - 0.5f))
            {
                foreach (Row r in rows)
                {
                    if (r.Heading)
                    {
                        y += 6;
                        Draw.Text(g, r.Text, bold, theme.Text, new Rectangle(20, y, ClientSize.Width - 40, 24), TextFormatFlags.Left);
                        y += 28;
                        continue;
                    }
                    // the keys as a rounded "key cap", the explanation beside it
                    Size size = TextRenderer.MeasureText(r.Keys, small);
                    RectangleF cap = new RectangleF(20, y + 2, size.Width + 12, 22);
                    using (GraphicsPath p = Draw.Rounded(cap, 4))
                    {
                        using (SolidBrush b = new SolidBrush(theme.Raised)) g.FillPath(b, p);
                        using (Pen pen = new Pen(theme.Border)) g.DrawPath(pen, p);
                    }
                    Draw.Text(g, r.Keys, small, theme.Text, Rectangle.Round(cap), TextFormatFlags.HorizontalCenter);
                    Draw.Text(g, r.Text, Font, theme.Muted, new Rectangle(176, y, ClientSize.Width - 196, 26), TextFormatFlags.Left);
                    y += 28;
                }
            }
        }
    }
}
