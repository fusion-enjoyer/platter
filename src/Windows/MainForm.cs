using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    public class MainForm : Form
    {
        readonly DropPanel drop = new DropPanel();
        readonly Label driveLabel = new Label();
        readonly ComboBox drives = new ComboBox();
        readonly Label status = new Label();
        readonly Button burn = new Button();
        readonly Label note = new Label();
        Album album;

        public MainForm(string startFolder)
        {
            Text = "Platter";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(400, 440);
            AllowDrop = true;

            Icon appIcon = null;
            try { appIcon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location); } catch (Exception) { }
            if (appIcon != null)
            {
                Icon = appIcon;
                drop.Icon = new Icon(appIcon, 48, 48).ToBitmap();
            }

            drop.SetBounds(24, 24, 352, 160);
            drop.AllowDrop = true;
            drop.Click += delegate { ChooseFolder(); };
            drop.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) ChooseFolder();
            };

            driveLabel.Text = L.S("Drive", "Sürücü");
            driveLabel.ForeColor = Color.FromArgb(110, 112, 118);
            driveLabel.SetBounds(24, 202, 352, 20);

            drives.DropDownStyle = ComboBoxStyle.DropDownList;
            drives.SetBounds(24, 224, 352, 28);

            status.SetBounds(24, 266, 352, 80);
            status.ForeColor = Color.FromArgb(60, 62, 68);

            burn.Text = L.S("Burn", "Yaz");
            burn.SetBounds(24, 360, 352, 44);
            burn.FlatStyle = FlatStyle.Flat;
            burn.FlatAppearance.BorderSize = 0;
            burn.BackColor = Color.FromArgb(32, 33, 36);
            burn.ForeColor = Color.White;
            burn.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            burn.Cursor = Cursors.Hand;
            burn.Click += delegate { OnBurn(); };

            note.SetBounds(24, 410, 352, 20);
            note.ForeColor = Color.FromArgb(140, 142, 148);
            note.TextAlign = ContentAlignment.MiddleCenter;

            Controls.AddRange(new Control[] { drop, driveLabel, drives, status, burn, note });

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            drop.DragEnter += OnDragEnter;
            drop.DragDrop += OnDragDrop;
            DragLeave += delegate { SetHot(false); };
            drop.DragLeave += delegate { SetHot(false); };
            Activated += delegate { LoadDrives(); };
            Shown += delegate { ActiveControl = drop; };

            ShowEmpty();
            LoadDrives();
            if (!string.IsNullOrEmpty(startFolder) && Directory.Exists(startFolder)) LoadFolder(startFolder);
        }

        void SetHot(bool hot)
        {
            drop.Hot = hot;
            drop.Invalidate();
        }

        void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                SetHot(true);
            }
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            SetHot(false);
            string[] items = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (items == null || items.Length == 0) return;
            string first = items[0];
            string folder = Directory.Exists(first) ? first : Path.GetDirectoryName(first);
            if (!string.IsNullOrEmpty(folder)) LoadFolder(folder);
        }

        void ChooseFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L.S("Choose the folder with your music", "Müziklerin olduğu klasörü seç");
                if (dialog.ShowDialog(this) == DialogResult.OK) LoadFolder(dialog.SelectedPath);
            }
        }

        void ShowEmpty()
        {
            album = null;
            drop.Title = L.S("Drop a music folder here", "Müzik klasörünü buraya bırak");
            drop.Subtitle = L.S("or click to choose", "ya da tıklayıp seç");
            drop.Invalidate();
            status.Text = "";
        }

        void LoadFolder(string folder)
        {
            try
            {
                album = AlbumScanner.Scan(folder);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
                ShowEmpty();
                status.Text = L.S("Couldn't read that folder.", "Bu klasör okunamadı.");
                return;
            }

            drop.Title = album.Name;
            if (album.Tracks.Count == 0)
            {
                drop.Subtitle = L.S("No tracks", "Parça yok");
                status.Text = L.S("This folder has no FLAC or WAV files.", "Bu klasörde FLAC ya da WAV dosyası yok.");
            }
            else
            {
                drop.Subtitle = album.Tracks.Count + L.S(" tracks · ", " parça · ") + album.Minutes + L.S(" min", " dk");
                status.Text = Problems(album);
            }
            drop.Invalidate();
        }

        static string Problems(Album a)
        {
            StringBuilder text = new StringBuilder();
            List<TrackInfo> unreadable = a.Unreadable;
            List<TrackInfo> wrong = a.WrongFormat;
            if (unreadable.Count > 0)
                text.AppendLine(L.S("Can't read: ", "Okunamıyor: ") + Names(unreadable));
            if (wrong.Count > 0)
                text.AppendLine(L.S("Not 44.1 kHz / 16-bit stereo: ", "44.1 kHz / 16 bit stereo değil: ") + Names(wrong));
            if (!a.FitsOnCd)
                text.AppendLine(L.S("Too long for a CD: ", "CD için çok uzun: ") + a.Minutes + L.S(" min (limit 79).", " dk (sınır 79)."));
            if (text.Length == 0)
                return L.S("Ready to burn.", "Yazmaya hazır.");
            return text.ToString().TrimEnd();
        }

        static string Names(List<TrackInfo> tracks)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < tracks.Count && i < 3; i++) names.Add(tracks[i].FileName);
            string text = string.Join(", ", names.ToArray());
            if (tracks.Count > 3) text += " +" + (tracks.Count - 3);
            return text;
        }

        void LoadDrives()
        {
            string selected = drives.SelectedItem == null ? null : ((DriveItem)drives.SelectedItem).Letter;
            List<DriveItem> found = DriveList.Find();

            bool same = found.Count == drives.Items.Count;
            for (int i = 0; same && i < found.Count; i++)
                same = ((DriveItem)drives.Items[i]).Letter == found[i].Letter;
            if (same) return;

            drives.Items.Clear();
            foreach (DriveItem d in found) drives.Items.Add(d);
            if (found.Count == 0)
            {
                drives.Items.Add(L.S("No CD drive found", "CD sürücüsü bulunamadı"));
                drives.Enabled = false;
            }
            else
            {
                drives.Enabled = true;
                int index = 0;
                for (int i = 0; i < found.Count; i++) if (found[i].Letter == selected) index = i;
                drives.SelectedIndex = index;
                return;
            }
            drives.SelectedIndex = 0;
        }

        void OnBurn()
        {
            if (album == null) { status.Text = L.S("Choose a music folder first.", "Önce bir müzik klasörü seç."); return; }
            if (!album.Ready) { status.Text = Problems(album); return; }
            note.Text = L.S("Burning isn't built yet.", "Yazma henüz eklenmedi.");
        }
    }
}
