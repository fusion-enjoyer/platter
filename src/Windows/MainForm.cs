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
        static readonly Color Text1 = Color.FromArgb(60, 62, 68);
        const int ClosedHeight = 524;
        const int OpenHeight = 700;

        // top: the drop box when the list is empty, otherwise name fields + track list + capacity
        readonly DropPanel drop = new DropPanel();
        readonly Label nameLabel = new Label();
        readonly TextBox nameBox = new TextBox();
        readonly Label artistLabel = new Label();
        readonly TextBox artistBox = new TextBox();
        readonly TrackList list = new TrackList();
        readonly Button addButton = new Button();
        readonly Button sortButton = new Button();
        readonly Button clearButton = new Button();
        readonly Label capLabel = new Label();
        readonly Label capRight = new Label();
        readonly CapacityBar capBar = new CapacityBar();

        // bottom: drive, disc, status, burn
        readonly Label driveLabel = new Label();
        readonly LinkLabel optionsLink = new LinkLabel();
        readonly ComboBox drives = new ComboBox();
        readonly Label discLabel = new Label();
        readonly Label status = new Label();
        readonly Button burn = new Button();
        readonly Label note = new Label();
        readonly ProgressBar bar = new ProgressBar();

        readonly Panel options = new Panel();
        readonly Label speedLabel = new Label();
        readonly ComboBox speedBox = new ComboBox();
        readonly Label gapLabel = new Label();
        readonly ComboBox gapBox = new ComboBox();
        readonly Label languageLabel = new Label();
        readonly ComboBox languageBox = new ComboBox();
        readonly CheckBox cdTextBox = new CheckBox();
        readonly CheckBox verifyBox = new CheckBox();
        readonly CheckBox testBox = new CheckBox();
        readonly CheckBox ejectBox = new CheckBox();

        readonly bool dryRun;
        readonly Settings settings;
        readonly Album album = new Album();
        DiscStatus disc = new DiscStatus();
        BurnOptions running;
        bool checking;
        bool recheck;
        bool busy;
        bool loading;

        public MainForm(string startFolder, bool dryRun)
        {
            this.dryRun = dryRun;
            settings = Settings.Load();
            ApplyLanguageSetting();

            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(400, settings.OptionsOpen ? OpenHeight : ClosedHeight);
            AllowDrop = true;

            Icon appIcon = null;
            try { appIcon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location); } catch (Exception) { }
            if (appIcon != null)
            {
                Icon = appIcon;
                drop.Icon = new Icon(appIcon, 48, 48).ToBitmap();
            }

            BuildTop();
            BuildBottom();
            BuildOptions();

            Controls.AddRange(new Control[] {
                drop, nameLabel, nameBox, artistLabel, artistBox, list, addButton, sortButton, clearButton, capLabel, capRight, capBar,
                driveLabel, optionsLink, drives, discLabel, status, bar, burn, note, options });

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
            DragLeave += delegate { SetHot(false); };
            Activated += delegate
            {
                LoadDrives();
                if (!checking) RefreshDisc();
            };
            Shown += delegate { ActiveControl = album.Tracks.Count > 0 ? (Control)list : drop; };

            ApplyTexts();
            LoadDrives();
            if (!string.IsNullOrEmpty(startFolder) && Directory.Exists(startFolder)) AddPaths(new string[] { startFolder }, 0);
            else ShowList();
        }

        // ---------- layout ----------

        void BuildTop()
        {
            drop.SetBounds(24, 16, 352, 304);
            drop.AllowDrop = true;
            drop.Click += delegate { ChooseFolder(); };
            drop.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) ChooseFolder();
            };
            drop.DragEnter += OnDragEnter;
            drop.DragDrop += OnDragDrop;
            drop.DragLeave += delegate { SetHot(false); };

            nameLabel.SetBounds(24, 19, 74, 20);
            nameBox.SetBounds(100, 16, 276, 24);
            nameBox.MaxLength = CdText.MaxLength;
            artistLabel.SetBounds(24, 49, 74, 20);
            artistBox.SetBounds(100, 46, 276, 24);
            artistBox.MaxLength = CdText.MaxLength;
            nameLabel.ForeColor = Grey;
            artistLabel.ForeColor = Grey;
            nameBox.TextChanged += delegate { if (!loading) album.Title = nameBox.Text; };
            artistBox.TextChanged += delegate { if (!loading) album.Artist = artistBox.Text; };

            list.SetBounds(24, 78, 352, 176);
            list.Changed += delegate { ShowList(); };
            list.FilesDropped += delegate(string[] paths, int before) { AddPaths(paths, before); };

            addButton.SetBounds(24, 260, 116, 26);
            sortButton.SetBounds(146, 260, 104, 26);
            clearButton.SetBounds(256, 260, 120, 26);
            foreach (Button b in new Button[] { addButton, sortButton, clearButton })
            {
                b.FlatStyle = FlatStyle.System;
                b.Font = new Font("Segoe UI", 9f);
            }
            addButton.Click += delegate { ChooseFiles(); };
            sortButton.Click += delegate { album.SortByName(); ShowList(); };
            clearButton.Click += delegate { album.Clear(); ShowList(); };

            capLabel.SetBounds(24, 293, 200, 18);
            capLabel.ForeColor = Text1;
            capRight.SetBounds(196, 293, 180, 18);
            capRight.TextAlign = ContentAlignment.TopRight;
            capBar.SetBounds(24, 314, 352, 6);
        }

        void BuildBottom()
        {
            driveLabel.ForeColor = Grey;
            driveLabel.SetBounds(24, 334, 200, 20);

            optionsLink.SetBounds(226, 334, 150, 20);
            optionsLink.TextAlign = ContentAlignment.TopRight;
            optionsLink.LinkBehavior = LinkBehavior.HoverUnderline;
            optionsLink.LinkColor = Grey;
            optionsLink.ActiveLinkColor = Text1;
            optionsLink.LinkClicked += delegate { ToggleOptions(); };

            drives.DropDownStyle = ComboBoxStyle.DropDownList;
            drives.SetBounds(24, 356, 352, 26);
            drives.SelectedIndexChanged += delegate { RefreshDisc(); };

            discLabel.SetBounds(24, 386, 352, 20);
            discLabel.ForeColor = Grey;

            status.SetBounds(24, 408, 352, 34);
            status.ForeColor = Text1;

            bar.SetBounds(24, 444, 352, 6);
            bar.Maximum = 1000;
            bar.Visible = false;

            burn.SetBounds(24, 456, 352, 40);
            burn.FlatStyle = FlatStyle.Flat;
            burn.FlatAppearance.BorderSize = 0;
            burn.BackColor = Color.FromArgb(32, 33, 36);
            burn.ForeColor = Color.White;
            burn.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            burn.Cursor = Cursors.Hand;
            burn.Click += delegate { OnBurn(); };

            note.SetBounds(24, 500, 352, 18);
            note.ForeColor = Color.FromArgb(140, 142, 148);
            note.TextAlign = ContentAlignment.MiddleCenter;
        }

        void BuildOptions()
        {
            options.SetBounds(0, ClosedHeight, 400, OpenHeight - ClosedHeight);
            options.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen line = new Pen(Color.FromArgb(225, 226, 230))) e.Graphics.DrawLine(line, 24, 0, 376, 0);
            };

            speedLabel.SetBounds(24, 16, 170, 22);
            speedBox.SetBounds(200, 12, 176, 26);
            gapLabel.SetBounds(24, 48, 170, 22);
            gapBox.SetBounds(200, 44, 176, 26);
            languageLabel.SetBounds(24, 80, 170, 22);
            languageBox.SetBounds(200, 76, 176, 26);
            cdTextBox.SetBounds(24, 114, 176, 24);
            verifyBox.SetBounds(200, 114, 176, 24);
            testBox.SetBounds(24, 142, 176, 24);
            ejectBox.SetBounds(200, 142, 176, 24);

            foreach (ComboBox box in new ComboBox[] { speedBox, gapBox, languageBox }) box.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (Label label in new Label[] { speedLabel, gapLabel, languageLabel }) label.ForeColor = Text1;

            loading = true;
            cdTextBox.Checked = settings.CdText;
            verifyBox.Checked = settings.Verify;
            testBox.Checked = settings.TestFirst;
            ejectBox.Checked = settings.Eject;
            loading = false;

            speedBox.SelectedIndexChanged += delegate { if (!loading) { settings.Speed = Settings.Speeds[Math.Max(0, speedBox.SelectedIndex)]; settings.Save(); } };
            gapBox.SelectedIndexChanged += delegate { if (!loading) { settings.GapSeconds = gapBox.SelectedIndex == 1 ? 2 : 0; settings.Save(); UpdateCapacity(); UpdateStatus(); } };
            languageBox.SelectedIndexChanged += delegate
            {
                if (loading) return;
                settings.Language = languageBox.SelectedIndex == 1 ? "en" : languageBox.SelectedIndex == 2 ? "tr" : "auto";
                settings.Save();
                ApplyLanguageSetting();
                ApplyTexts();
            };
            cdTextBox.CheckedChanged += delegate { if (!loading) { settings.CdText = cdTextBox.Checked; settings.Save(); } };
            verifyBox.CheckedChanged += delegate { if (!loading) { settings.Verify = verifyBox.Checked; settings.Save(); } };
            testBox.CheckedChanged += delegate { if (!loading) { settings.TestFirst = testBox.Checked; settings.Save(); } };
            ejectBox.CheckedChanged += delegate { if (!loading) { settings.Eject = ejectBox.Checked; settings.Save(); } };

            options.Controls.AddRange(new Control[] { speedLabel, speedBox, gapLabel, gapBox, languageLabel, languageBox, cdTextBox, verifyBox, testBox, ejectBox });
        }

        void ToggleOptions()
        {
            settings.OptionsOpen = !settings.OptionsOpen;
            settings.Save();
            ClientSize = new Size(400, settings.OptionsOpen ? OpenHeight : ClosedHeight);
            ApplyTexts();
        }

        void ApplyLanguageSetting()
        {
            L.Turkish = settings.Language == "tr" || (settings.Language == "auto" && L.SystemTurkish);
        }

        /// <summary>Sets every text in the current language; called at start and when the language changes.</summary>
        void ApplyTexts()
        {
            Text = dryRun ? L.S("Platter (test run)", "Platter (deneme)") : "Platter";
            nameLabel.Text = L.S("Disc name", "Disk adı");
            artistLabel.Text = L.S("Artist", "Sanatçı");
            list.SetHeaders(L.S("Track", "Şarkı"), L.S("Time", "Süre"));
            addButton.Text = L.S("+ Add files", "+ Dosya ekle");
            sortButton.Text = L.S("Sort A-Z", "A-Z sırala");
            clearButton.Text = L.S("Clear list", "Listeyi temizle");
            driveLabel.Text = L.S("Drive", "Sürücü");
            optionsLink.Text = (settings.OptionsOpen ? "▴ " : "▾ ") + L.S("Options", "Seçenekler");
            if (!busy) burn.Text = L.S("Burn", "Yaz");

            speedLabel.Text = L.S("Write speed", "Yazma hızı");
            gapLabel.Text = L.S("Gap between tracks", "Parçalar arası");
            languageLabel.Text = L.S("Language", "Dil");
            cdTextBox.Text = L.S("Track titles (CD-Text)", "Şarkı isimleri (CD-Text)");
            verifyBox.Text = L.S("Verify after burning", "Yazınca doğrula");
            testBox.Text = L.S("Test run first", "Önce deneme yazması");
            ejectBox.Text = L.S("Eject when done", "Bitince CD'yi çıkar");

            loading = true;
            Fill(speedBox, new string[] { L.S("Automatic", "Otomatik"), "4x", "8x", L.S("10x (recommended)", "10x (önerilen)"), "16x", "24x" },
                 Math.Max(0, Array.IndexOf(Settings.Speeds, settings.Speed)));
            Fill(gapBox, new string[] { L.S("None (like the album)", "Yok (albüm gibi)"), L.S("2 seconds", "2 saniye") }, settings.GapSeconds == 2 ? 1 : 0);
            Fill(languageBox, new string[] { L.S("Windows language", "Windows dili"), "English", "Türkçe" },
                 settings.Language == "en" ? 1 : settings.Language == "tr" ? 2 : 0);
            loading = false;

            drop.Title = L.S("Drop music here", "Müzikleri buraya bırak");
            drop.Subtitle = L.S("a folder or single files · or click to choose a folder", "klasör ya da tek tek dosya · ya da tıklayıp klasör seç");
            drop.Invalidate();
            UpdateCapacity();
            UpdateStatus();
            if (!checking && !busy) ShowDisc();
        }

        static void Fill(ComboBox box, string[] items, int selected)
        {
            box.Items.Clear();
            box.Items.AddRange(items);
            box.SelectedIndex = selected;
        }

        // ---------- the track list ----------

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
            string[] items = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (items != null) AddPaths(items, album.Tracks.Count);
        }

        void ChooseFolder()
        {
            if (busy) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L.S("Choose the folder with your music", "Müziklerin olduğu klasörü seç");
                if (dialog.ShowDialog(this) == DialogResult.OK) AddPaths(new string[] { dialog.SelectedPath }, album.Tracks.Count);
            }
        }

        void ChooseFiles()
        {
            if (busy) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Multiselect = true;
                dialog.Title = L.S("Add music files", "Müzik dosyası ekle");
                List<string> patterns = new List<string>(new string[] { "*.flac", "*.wav", "*.aif", "*.aiff", "*.aifc" });
                foreach (string ext in Codecs.Extensions) patterns.Add("*" + ext);
                string all = string.Join(";", patterns.ToArray());
                dialog.Filter = L.S("Music files", "Müzik dosyaları") + " (" + all.Replace(";", ", ") + ")|" + all;
                if (dialog.ShowDialog(this) == DialogResult.OK) AddPaths(dialog.FileNames, album.Tracks.Count);
            }
        }

        /// <summary>Adds dropped or chosen files and folders to the list at <paramref name="index"/>.</summary>
        void AddPaths(string[] paths, int index)
        {
            if (busy) return;
            List<TrackInfo> found;
            try
            {
                found = AlbumScanner.ScanPaths(paths);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
                ShowList();
                SetStatus(L.S("Couldn't read that folder.", "Bu klasör okunamadı."), Red);
                return;
            }

            int added = album.Add(found, index);
            ShowList();
            if (found.Count == 0)
                SetStatus(L.S("No music files Platter can read there.", "Orada Platter'ın okuyabildiği bir müzik dosyası yok."), Red);
            else if (added == 0)
                SetStatus(L.S("Those tracks are already in the list.", "Bu parçalar zaten listede."), Text1);
            else
                list.Select(Math.Min(index, album.Tracks.Count - 1));
        }

        /// <summary>Shows the list (or the drop box when it is empty) and everything that depends on it.</summary>
        void ShowList()
        {
            if (album.Tracks.Count == 0) album.Clear();
            bool has = album.Tracks.Count > 0;
            drop.Visible = !has;
            foreach (Control c in new Control[] { nameLabel, nameBox, artistLabel, artistBox, list, addButton, sortButton, clearButton, capLabel, capRight, capBar })
                c.Visible = has;

            list.Display(album);
            loading = true;
            if (!album.TitleChosen || nameBox.Text != album.Title) nameBox.Text = album.Title;
            if (!album.ArtistChosen || artistBox.Text != album.Artist) artistBox.Text = album.Artist;
            loading = false;
            UpdateCapacity();
            UpdateStatus();
        }

        // Sectors the list needs on the disc: the tracks, the 2 seconds before track 1, and gaps when they are on.
        long NeededSectors()
        {
            long gaps = album.Tracks.Count > 1 ? (album.Tracks.Count - 1) * settings.GapSeconds * 75L : 0;
            return album.TotalSectors + Album.LeadInGap + gaps;
        }

        long DiscSectors()
        {
            return disc.Kind == DiscKind.Blank && disc.FreeSectors > 0 ? disc.FreeSectors : Album.CdSectors;
        }

        static string Time(long sectors)
        {
            long seconds = Math.Abs(sectors) / 75;
            return seconds / 60 + ":" + (seconds % 60).ToString("00");
        }

        void UpdateCapacity()
        {
            if (album.Tracks.Count == 0) return;
            long needed = NeededSectors(), room = DiscSectors(), left = room - needed;
            capLabel.Text = album.Tracks.Count + L.S(" tracks · ", " parça · ") + Time(album.TotalSectors);
            if (left >= 0)
            {
                capRight.ForeColor = Green;
                capRight.Text = Time(left) + L.S(" left", " boş kalacak");
            }
            else
            {
                capRight.ForeColor = Red;
                capRight.Text = Time(left) + L.S(" too long", " taşıyor");
            }
            capBar.SetValue((double)needed / room, left < 0);
        }

        // What is wrong with the tracks themselves; empty when they are fine.
        static string Problems(Album a)
        {
            StringBuilder text = new StringBuilder();
            List<TrackInfo> unreadable = a.Unreadable;
            List<TrackInfo> wrong = a.WrongFormat;
            if (unreadable.Count > 0)
                text.AppendLine(L.S("Can't read: ", "Okunamıyor: ") + Names(unreadable));
            if (wrong.Count > 0)
                text.AppendLine(L.S("Can't convert: ", "Dönüştürülemiyor: ") + Names(wrong));
            if (a.Tracks.Count > 99)
                text.AppendLine(L.S("A CD holds at most 99 tracks.", "Bir CD en fazla 99 parça alır."));
            return text.ToString().TrimEnd();
        }

        static string Names(List<TrackInfo> tracks)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < tracks.Count && i < 2; i++) names.Add(tracks[i].FileName);
            string text = string.Join(", ", names.ToArray());
            if (tracks.Count > 2) text += " +" + (tracks.Count - 2);
            return text;
        }

        void SetStatus(string text, Color color)
        {
            status.ForeColor = color;
            status.Text = text;
        }

        void UpdateStatus()
        {
            if (busy) return;
            if (album.Tracks.Count == 0) { SetStatus("", Text1); return; }

            string problems = Problems(album);
            if (problems.Length > 0) { SetStatus(problems, Red); return; }

            long left = DiscSectors() - NeededSectors();
            if (left < 0)
                SetStatus(L.S("The list is ", "Liste diske ") + Time(left) + L.S(" too long for the disc. Remove a track.", " fazla geliyor. Bir parça çıkar."), Red);
            else if (disc.Kind == DiscKind.Blank)
                SetStatus(L.S("Ready to burn.", "Yazmaya hazır."), Text1);
            else
                SetStatus(L.S("The list is fine. Insert a blank CD-R.", "Liste uygun. Boş bir CD-R tak."), Text1);
        }

        // ---------- drive and disc ----------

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
                UpdateCapacity();
                UpdateStatus();
                return;
            }

            checking = true;
            disc = new DiscStatus();
            discLabel.ForeColor = Grey;
            discLabel.Text = L.S("Checking the disc…", "Disk kontrol ediliyor…");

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
                        UpdateCapacity();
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

        // ---------- burning ----------

        void OnBurn()
        {
            if (busy || checking) return;
            note.Text = "";
            if (album.Tracks.Count == 0) { SetStatus(L.S("Add some music first.", "Önce müzik ekle."), Text1); return; }
            if (!album.Ready || Problems(album).Length > 0) { UpdateStatus(); return; }
            DriveItem drive = drives.SelectedItem as DriveItem;
            if (drive == null) { discLabel.Text = L.S("No CD drive found", "CD sürücüsü bulunamadı"); return; }
            if (disc.Kind != DiscKind.Blank) { RefreshDisc(); return; }
            if (NeededSectors() > disc.FreeSectors) { UpdateStatus(); return; }

            string name = album.Title.Length > 0 ? "\"" + album.Title + "\" " : "";
            string question = dryRun
                ? string.Format(L.S("Do a test run of {0}({1} tracks, {2}) on {3}?\n\nNothing will be written.",
                                    "{0}({1} parça, {2}) için {3} sürücüsünde deneme yazması yapılsın mı?\n\nDiske hiçbir şey yazılmaz."),
                                name, album.Tracks.Count, Time(album.TotalSectors), drive.Letter)
                : string.Format(L.S("Burn {0}({1} tracks, {2}) to {3}?\n\nThis can't be undone.",
                                    "{0}({1} parça, {2}) {3} sürücüsüne yazılsın mı?\n\nBu geri alınamaz."),
                                name, album.Tracks.Count, Time(album.TotalSectors), drive.Letter);
            if (MessageBox.Show(this, question, "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            StartBurn(drive);
        }

        void StartBurn(DriveItem drive)
        {
            // Burn a snapshot, so the list can't change underneath the burner.
            Album snapshot = new Album();
            snapshot.Add(album.Tracks);
            snapshot.Title = album.Title;
            snapshot.Artist = album.Artist;

            BurnOptions o = new BurnOptions();
            o.Speed = settings.Speed;
            o.CdText = settings.CdText;
            o.GapSeconds = settings.GapSeconds;
            o.TestFirst = settings.TestFirst;
            o.Verify = settings.Verify && !dryRun;
            o.Eject = settings.Eject && !dryRun;
            o.Dummy = dryRun;
            running = o;

            SetBusy(true, L.S("Preparing tracks…", "Parçalar hazırlanıyor…"), 0);
            ThreadPool.QueueUserWorkItem(delegate
            {
                BurnResult result = Burner.Run(snapshot, drive, o, delegate(BurnProgress p)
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
            string where = p.Track + " / " + p.Tracks + " · " + L.Percent(p.Fraction);
            switch (p.Phase)
            {
                case "prepare":
                    SetBusy(true, prefix + L.S("Preparing tracks… ", "Parçalar hazırlanıyor… ") + p.Track + " / " + p.Tracks, p.Fraction);
                    break;
                case "test":
                    SetBusy(true, L.S("Test run with the laser off · track ", "Lazer kapalı deneme · parça ") + where, p.Fraction);
                    break;
                case "burn":
                    SetBusy(true, prefix + L.S("Burning track ", "Parça yazılıyor ") + where, p.Fraction);
                    break;
                case "verify":
                    SetBusy(true, L.S("Verifying track ", "Doğrulanıyor: parça ") + where, p.Fraction);
                    break;
                default:
                    SetBusy(true, prefix + L.S("Finishing the disc…", "Disk kapatılıyor…"), 1);
                    break;
            }
        }

        void FinishBurn(BurnResult result)
        {
            SetBusy(false, "", 0);
            if (result.Ok)
            {
                if (dryRun)
                    SetStatus(L.S("Test run finished. Nothing was written.", "Deneme bitti. Diske hiçbir şey yazılmadı."), Green);
                else if (result.Verify != null)
                    SetStatus(L.S("Done. The disc matches your files.", "Bitti. Disk dosyalarınla birebir aynı."), Green);
                else
                    SetStatus(L.S("Done. Your CD is ready.", "Bitti. CD'n hazır."), Green);
                note.Text = running != null && running.Eject ? L.S("The tray was opened.", "Sürücü tepsisi açıldı.") : "";
                RefreshDisc();
                return;
            }

            string text;
            switch (result.Problem)
            {
                case "tools": text = L.S("CD tools missing. Run tools\\get-tools.ps1.", "CD araçları yok. tools\\get-tools.ps1 çalıştır."); break;
                case "match": text = L.S("Couldn't identify the drive.", "Sürücü tanınamadı."); break;
                case "decode": text = L.S("Couldn't prepare the tracks.", "Parçalar hazırlanamadı."); break;
                case "test":
                    text = L.S("The test run failed, so nothing was written. The disc is still blank.",
                               "Deneme yazması başarısız oldu, diske hiçbir şey yazılmadı. Disk hâlâ boş.");
                    break;
                case "verify":
                    if (result.Verify == null)
                        text = L.S("Burned, but the disc couldn't be read back to check it.", "Yazıldı ama disk kontrol için geri okunamadı.");
                    else
                        text = string.Format(L.S("Burned, but {0} sectors don't match your files. The disc may skip.",
                                                 "Yazıldı ama {0} sektör dosyalarınla uyuşmuyor. Disk takılabilir."),
                                             result.Verify.Different + result.Verify.Unreadable);
                    break;
                default: text = L.S("Burning failed. The disc may be unusable.", "Yazma başarısız oldu. Disk kullanılamaz olabilir."); break;
            }
            SetStatus(text, Red);
            if (result.Detail.Length > 0)
                MessageBox.Show(this, text + "\n\n" + result.Detail, "Platter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            RefreshDisc();
        }

        // While busy the window shows progress and ignores everything else.
        void SetBusy(bool on, string text, double fraction)
        {
            busy = on;
            foreach (Control c in new Control[] { drop, nameBox, artistBox, list, addButton, sortButton, clearButton, options })
                c.Enabled = !on;
            drives.Enabled = !on && drives.Items.Count > 0 && drives.Items[0] is DriveItem;
            burn.Cursor = on ? Cursors.Default : Cursors.Hand; // stays enabled so it keeps readable; OnBurn ignores clicks while busy
            burn.Text = on ? L.S("Burning…", "Yazılıyor…") : L.S("Burn", "Yaz");
            bar.Visible = on;
            if (on)
            {
                SetStatus(text, Text1);
                bar.Value = Math.Max(0, Math.Min(1000, (int)(fraction * 1000)));
                note.Text = L.S("Don't unplug the drive or let the computer sleep.", "Sürücüyü çıkarma, bilgisayarı uykuya alma.");
            }
        }
    }
}
