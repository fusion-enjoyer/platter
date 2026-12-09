using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    public class MainForm : Form
    {
        static readonly Color Grey = Color.FromArgb(110, 112, 118);
        static readonly Color Green = Color.FromArgb(46, 125, 50);
        static readonly Color Red = Color.FromArgb(183, 28, 28);

        readonly DropPanel drop = new DropPanel();
        readonly Label driveLabel = new Label();
        readonly ComboBox drives = new ComboBox();
        readonly Label discLabel = new Label();
        readonly Label status = new Label();
        readonly Button burn = new Button();
        readonly Label note = new Label();
        readonly ProgressBar bar = new ProgressBar();
        readonly bool dryRun;
        Album album;
        DiscStatus disc = new DiscStatus();
        bool checking;
        bool recheck;
        bool busy;

        public MainForm(string startFolder, bool dryRun)
        {
            this.dryRun = dryRun;
            Text = dryRun ? "Platter (test run)" : "Platter";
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
            driveLabel.ForeColor = Grey;
            driveLabel.SetBounds(24, 202, 352, 20);

            drives.DropDownStyle = ComboBoxStyle.DropDownList;
            drives.SetBounds(24, 224, 352, 28);
            drives.SelectedIndexChanged += delegate { RefreshDisc(); };

            discLabel.SetBounds(24, 258, 352, 22);
            discLabel.ForeColor = Grey;

            status.SetBounds(24, 290, 352, 62);
            status.ForeColor = Color.FromArgb(60, 62, 68);

            bar.SetBounds(24, 338, 352, 8);
            bar.Maximum = 1000;
            bar.Visible = false;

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

            Controls.AddRange(new Control[] { drop, driveLabel, drives, discLabel, status, bar, burn, note });

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!busy) return;
                DialogResult answer = MessageBox.Show(this,
                    L.S("The disc is still being written. Closing now can ruin it. Close anyway?",
                        "Disk hâlâ yazılıyor. Şimdi kapatmak diski bozabilir. Yine de kapatılsın mı?"),
                    "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) e.Cancel = true;
            };

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            drop.DragEnter += OnDragEnter;
            drop.DragDrop += OnDragDrop;
            DragLeave += delegate { SetHot(false); };
            drop.DragLeave += delegate { SetHot(false); };
            Activated += delegate
            {
                LoadDrives();
                if (!checking) RefreshDisc();
            };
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
            if (!busy && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                SetHot(true);
            }
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            SetHot(false);
            if (busy) return;
            string[] items = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (items == null || items.Length == 0) return;
            string first = items[0];
            string folder = Directory.Exists(first) ? first : Path.GetDirectoryName(first);
            if (!string.IsNullOrEmpty(folder)) LoadFolder(folder);
        }

        void ChooseFolder()
        {
            if (busy) return;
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

            drop.Title = album.Title;
            if (album.Tracks.Count == 0)
            {
                drop.Subtitle = L.S("No tracks", "Parça yok");
            }
            else
            {
                string counts = album.Tracks.Count + L.S(" tracks · ", " parça · ") + album.Minutes + L.S(" min", " dk");
                drop.Subtitle = album.Artist.Length > 0 ? album.Artist + " · " + counts : counts;
            }
            drop.Invalidate();
            UpdateStatus();
        }

        // What is wrong with the album itself; empty when it is fine.
        static string Problems(Album a)
        {
            if (a.Tracks.Count == 0)
                return L.S("This folder has no FLAC or WAV files.", "Bu klasörde FLAC ya da WAV dosyası yok.");

            StringBuilder text = new StringBuilder();
            List<TrackInfo> unreadable = a.Unreadable;
            List<TrackInfo> wrong = a.WrongFormat;
            if (unreadable.Count > 0)
                text.AppendLine(L.S("Can't read: ", "Okunamıyor: ") + Names(unreadable));
            if (wrong.Count > 0)
                text.AppendLine(L.S("Not 44.1 kHz / 16-bit stereo: ", "44.1 kHz / 16 bit stereo değil: ") + Names(wrong));
            if (!a.FitsOnCd)
                text.AppendLine(L.S("Too long for a CD: ", "CD için çok uzun: ") + a.Minutes + L.S(" min (limit 79).", " dk (sınır 79)."));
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

        void UpdateStatus()
        {
            if (album == null) { status.Text = ""; return; }

            string problems = Problems(album);
            if (problems.Length > 0) { status.Text = problems; return; }

            if (disc.Kind == DiscKind.Blank)
            {
                if (album.TotalSectors > disc.FreeSectors)
                    status.Text = L.S("The album is ", "Albüm ") + album.Minutes + L.S(" min but the disc holds ", " dk, disk ") + disc.FreeMinutes + L.S(" min.", " dk alıyor.");
                else
                    status.Text = L.S("Ready to burn.", "Yazmaya hazır.");
            }
            else
            {
                status.Text = L.S("The album is fine. Insert a blank CD-R.", "Albüm uygun. Boş bir CD-R tak.");
            }
        }

        void LoadDrives()
        {
            if (busy) return;
            string selected = drives.SelectedItem is DriveItem ? ((DriveItem)drives.SelectedItem).Letter : null;
            List<DriveItem> found = DriveList.Find();

            bool same = found.Count > 0 && found.Count == drives.Items.Count;
            for (int i = 0; same && i < found.Count; i++)
                same = drives.Items[i] is DriveItem && ((DriveItem)drives.Items[i]).Letter == found[i].Letter;
            if (same) return;
            if (found.Count == 0 && drives.Items.Count == 1 && !(drives.Items[0] is DriveItem)) return;

            drives.Items.Clear();
            if (found.Count == 0)
            {
                drives.Items.Add(L.S("No CD drive found", "CD sürücüsü bulunamadı"));
                drives.Enabled = false;
                drives.SelectedIndex = 0;
                return;
            }
            foreach (DriveItem d in found) drives.Items.Add(d);
            drives.Enabled = true;
            int index = 0;
            for (int i = 0; i < found.Count; i++) if (found[i].Letter == selected) index = i;
            drives.SelectedIndex = index;
        }

        // Looks at the disc on a worker thread; cdrecord can take several seconds.
        void RefreshDisc()
        {
            if (busy) return; // never poke the drive while it is writing
            if (checking) { recheck = true; return; }
            DriveItem drive = drives.SelectedItem as DriveItem;
            if (drive == null)
            {
                disc = new DiscStatus();
                discLabel.Text = "";
                UpdateStatus();
                return;
            }

            checking = true;
            disc = new DiscStatus();
            discLabel.ForeColor = Grey;
            discLabel.Text = L.S("Checking the disc…", "Disk kontrol ediliyor…");
            UpdateStatus();

            ThreadPool.QueueUserWorkItem(delegate
            {
                DiscStatus result = DiscCheck.Check(drive);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        checking = false;
                        disc = result;
                        ShowDisc();
                        UpdateStatus();
                        if (recheck) { recheck = false; RefreshDisc(); }
                    });
                }
                catch (InvalidOperationException) { } // the window was closed meanwhile
            });
        }

        void ShowDisc()
        {
            discLabel.ForeColor = Red;
            switch (disc.Kind)
            {
                case DiscKind.Blank:
                    discLabel.ForeColor = Green;
                    discLabel.Text = L.S("Blank ", "Boş ") + disc.MediaType + " · " + disc.FreeMinutes + L.S(" min free", " dk boş");
                    break;
                case DiscKind.NoDisc:
                    discLabel.ForeColor = Grey;
                    discLabel.Text = L.S("No disc in the drive.", "Sürücüde disk yok.");
                    break;
                case DiscKind.NotBlank:
                    discLabel.Text = L.S("This disc isn't blank. Use a new CD-R.", "Bu disk boş değil. Yeni bir CD-R kullan.");
                    break;
                case DiscKind.NotCd:
                    discLabel.Text = L.S("This isn't a CD. Use a blank CD-R.", "Bu bir CD değil. Boş bir CD-R kullan.");
                    break;
                case DiscKind.Error:
                    if (disc.Detail == "tools")
                        discLabel.Text = L.S("CD tools missing. Run tools\\get-tools.ps1.", "CD araçları yok. tools\\get-tools.ps1 çalıştır.");
                    else if (disc.Detail == "match")
                        discLabel.Text = L.S("Couldn't identify the drive.", "Sürücü tanınamadı.");
                    else if (disc.Detail == "timeout")
                        discLabel.Text = L.S("The drive didn't answer.", "Sürücü yanıt vermedi.");
                    else
                        discLabel.Text = L.S("Couldn't read the drive.", "Sürücü okunamadı.");
                    break;
                default:
                    discLabel.Text = "";
                    break;
            }
        }

        void OnBurn()
        {
            if (busy || checking) return;
            note.Text = "";
            status.ForeColor = Color.FromArgb(60, 62, 68);
            if (album == null) { status.Text = L.S("Choose a music folder first.", "Önce bir müzik klasörü seç."); return; }
            if (!album.Ready) { UpdateStatus(); return; }
            DriveItem drive = drives.SelectedItem as DriveItem;
            if (drive == null) { discLabel.Text = L.S("No CD drive found", "CD sürücüsü bulunamadı"); return; }
            if (disc.Kind != DiscKind.Blank) { RefreshDisc(); return; }
            if (album.TotalSectors > disc.FreeSectors) { UpdateStatus(); return; }

            string question = dryRun
                ? string.Format(L.S("Do a test run of {0} tracks ({1} min) on {2}?\n\nNothing will be written.",
                                    "{0} parçanın ({1} dk) deneme yazması {2} sürücüsünde yapılsın mı?\n\nDiske hiçbir şey yazılmaz."),
                                album.Tracks.Count, album.Minutes, drive.Letter)
                : string.Format(L.S("Burn {0} tracks ({1} min) to {2}?\n\nThis can't be undone.",
                                    "{0} parça ({1} dk) {2} sürücüsüne yazılsın mı?\n\nBu geri alınamaz."),
                                album.Tracks.Count, album.Minutes, drive.Letter);
            if (MessageBox.Show(this, question, "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            StartBurn(album, drive);
        }

        void StartBurn(Album toBurn, DriveItem drive)
        {
            BurnOptions options = new BurnOptions();
            options.Dummy = dryRun;
            options.Eject = !dryRun;

            SetBusy(true, L.S("Preparing tracks…", "Parçalar hazırlanıyor…"), 0);
            ThreadPool.QueueUserWorkItem(delegate
            {
                BurnResult result = Burner.Run(toBurn, drive, options, delegate(BurnProgress p)
                {
                    try { BeginInvoke((MethodInvoker)delegate { ShowProgress(p); }); }
                    catch (InvalidOperationException) { }
                });
                try { BeginInvoke((MethodInvoker)delegate { FinishBurn(result); }); }
                catch (InvalidOperationException) { }
            });
        }

        void ShowProgress(BurnProgress p)
        {
            if (!busy) return;
            string prefix = dryRun ? L.S("Test run · ", "Deneme · ") : "";
            if (p.Phase == "prepare")
                SetBusy(true, prefix + L.S("Preparing tracks… ", "Parçalar hazırlanıyor… ") + p.Track + " / " + p.Tracks, p.Fraction);
            else if (p.Phase == "burn")
                SetBusy(true, prefix + L.S("Burning track ", "Parça yazılıyor ") + p.Track + " / " + p.Tracks + " · " + (int)(p.Fraction * 100) + "%", p.Fraction);
            else
                SetBusy(true, prefix + L.S("Finishing the disc…", "Disk kapatılıyor…"), 1);
        }

        void FinishBurn(BurnResult result)
        {
            SetBusy(false, "", 0);
            if (result.Ok)
            {
                status.ForeColor = Green;
                status.Text = dryRun
                    ? L.S("Test run finished. Nothing was written.", "Deneme bitti. Diske hiçbir şey yazılmadı.")
                    : L.S("Done. Your CD is ready.", "Bitti. CD'n hazır.");
                note.Text = dryRun ? "" : L.S("The tray was opened.", "Sürücü tepsisi açıldı.");
                RefreshDisc();
                return;
            }

            status.ForeColor = Red;
            switch (result.Problem)
            {
                case "tools": status.Text = L.S("CD tools missing. Run tools\\get-tools.ps1.", "CD araçları yok. tools\\get-tools.ps1 çalıştır."); break;
                case "match": status.Text = L.S("Couldn't identify the drive.", "Sürücü tanınamadı."); break;
                case "decode": status.Text = L.S("Couldn't prepare the tracks.", "Parçalar hazırlanamadı."); break;
                default: status.Text = L.S("Burning failed. The disc may be unusable.", "Yazma başarısız oldu. Disk kullanılamaz olabilir."); break;
            }
            if (result.Detail.Length > 0)
                MessageBox.Show(this, status.Text + "\n\n" + result.Detail, "Platter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            RefreshDisc();
        }

        // While busy the window shows progress and ignores everything else.
        void SetBusy(bool on, string text, double fraction)
        {
            busy = on;
            drop.Enabled = !on;
            drives.Enabled = !on && drives.Items.Count > 0 && drives.Items[0] is DriveItem;
            burn.Cursor = on ? Cursors.Default : Cursors.Hand; // stays enabled so it keeps readable; OnBurn ignores clicks while busy
            burn.Text = on ? L.S("Burning…", "Yazılıyor…") : L.S("Burn", "Yaz");
            bar.Visible = on;
            if (on)
            {
                status.ForeColor = Color.FromArgb(60, 62, 68);
                status.Text = text;
                bar.Value = Math.Max(0, Math.Min(1000, (int)(fraction * 1000)));
                note.Text = L.S("Don't unplug the drive or let the computer sleep.", "Sürücüyü çıkarma, bilgisayarı uykuya alma.");
            }
        }
    }
}
