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
        const int MainWidth = 400;
        const int OptionsWidth = 300;
        const int WindowHeight = 524;

        // top: the drop box when the list is empty, otherwise name fields + track list + capacity
        readonly DropPanel drop = new DropPanel();
        readonly Label nameLabel = new Label();
        readonly TextField nameField = new TextField();
        TextBox nameBox { get { return nameField.Box; } }
        readonly TrackList list = new TrackList();
        readonly RoundButton addButton = new RoundButton();
        readonly RoundButton sortButton = new RoundButton();
        readonly RoundButton clearButton = new RoundButton();
        readonly CapacityBar capBar = new CapacityBar();

        // bottom: drive, one status card, burn + options
        readonly Label driveLabel = new Label();
        readonly Picker drives = new Picker();
        readonly StatusCard card = new StatusCard();
        readonly RoundButton burn = new RoundButton();
        readonly IconButton gear = new IconButton();
        readonly IconButton historyButton = new IconButton();
        // Not shown: they hold the disc line, the status line and the small note; RefreshCard turns them into the card.
        readonly Label discLabel = new Label();
        readonly Label status = new Label();
        readonly Label note = new Label();
        double progress = -1;

        // options, in a column to the right
        readonly Panel options = new Panel();
        readonly Label optionsTitle = new Label();
        readonly IconButton closeOptions = new IconButton();
        readonly Label speedLabel = new Label();
        readonly Segmented speedBox = new Segmented();
        readonly Label gapLabel = new Label();
        readonly Segmented gapBox = new Segmented();
        readonly Label languageLabel = new Label();
        readonly Segmented languageBox = new Segmented();
        readonly Label themeLabel = new Label();
        readonly Segmented themeBox = new Segmented();
        readonly Label cdTextLabel = new Label();
        readonly Toggle cdTextBox = new Toggle();
        readonly Label verifyLabel = new Label();
        readonly Toggle verifyBox = new Toggle();
        readonly Label testLabel = new Label();
        readonly Toggle testBox = new Toggle();
        readonly Label autoBurnLabel = new Label();
        readonly Toggle autoBurnBox = new Toggle();
        readonly Label ejectLabel = new Label();
        readonly Toggle ejectBox = new Toggle();
        readonly RoundButton shortcutsButton = new RoundButton();
        readonly Dictionary<Control, InfoIcon> infos = new Dictionary<Control, InfoIcon>();
        readonly ToolTip tips = new ToolTip();

        readonly bool dryRun;
        readonly Settings settings;
        readonly Album album = new Album();
        DiscStatus disc = new DiscStatus();
        BurnOptions running;
        Album burning; // the list being burned, for the history
        string phase = ""; // the step of the running burn, from its progress reports
        bool checking;
        bool recheck;
        bool busy;
        bool resultShown; // a burn result stays in the card until the list changes or the next burn starts
        bool loading;
        bool analyzing;
        string cardAction = "";
        readonly TrimPanel trimPanel;

        Theme T
        {
            get { return settings.Dark ? Theme.DarkTheme : Theme.Light; }
        }

        public MainForm(string startFolder, bool dryRun)
        {
            this.dryRun = dryRun;
            settings = Settings.Load();
            L.Turkish = settings.Language == "tr";

            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(settings.OptionsOpen ? MainWidth + OptionsWidth : MainWidth, WindowHeight);
            AllowDrop = true;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F1) { ShowShortcuts(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.O && !busy) { ChooseFiles(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.H && !busy) { ShowHistory(); e.Handled = true; }
            };

            tips.AutoPopDelay = 20000;
            tips.InitialDelay = 300;
            tips.ReshowDelay = 100;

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
            trimPanel = new TrimPanel(tips);
            trimPanel.SetBounds(MainWidth, 0, OptionsWidth, WindowHeight);
            trimPanel.Visible = false;
            trimPanel.Applied += delegate { ShowList(); CloseTrim(); };
            trimPanel.CloseRequested += delegate { CloseTrim(); };
            trimPanel.Reverted += delegate { ShowList(); };
            trimPanel.ShortcutsRequested += delegate { ShowShortcuts(); };
            list.TrimRequested += delegate(int index) { OpenTrim(index); };
            FormClosed += delegate { TrimCache.Clear(); };

            Controls.AddRange(new Control[] {
                drop, nameLabel, nameField, list, addButton, sortButton, clearButton, capBar,
                driveLabel, drives, card, burn, historyButton, gear, options, trimPanel });
            foreach (Label holder in new Label[] { discLabel, status, note })
            {
                holder.TextChanged += delegate { RefreshCard(); };
                holder.ForeColorChanged += delegate { RefreshCard(); };
            }

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!busy) return;
                // Closing stops cdrecord too; it would otherwise go on writing without a window.
                string warning;
                if (phase == "prepare" || phase == "test" || running == null || running.Dummy)
                    warning = L.S("Closing now stops the test run. Nothing is written; the disc stays blank. Close?",
                                  "Şimdi kapatmak denemeyi durdurur. Diske bir şey yazılmaz, disk boş kalır. Kapatılsın mı?");
                else if (phase == "verify")
                    warning = L.S("The disc is written. Closing now only skips the check. Close?",
                                  "Disk yazıldı. Şimdi kapatmak yalnızca kontrolü atlar. Kapatılsın mı?");
                else
                    warning = L.S("The disc is being written. Closing now stops the burn and the disc will be unusable. Close anyway?",
                                  "Disk yazılıyor. Şimdi kapatmak yazmayı durdurur ve disk kullanılamaz olur. Yine de kapatılsın mı?");
                DialogResult answer = MessageBox.Show(this, warning, "Platter",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) { e.Cancel = true; return; }
                Tools.StopRunning();
            };

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            DragLeave += delegate { SetHot(false); };
            Activated += delegate
            {
                LoadDrives();
                if (!checking) RefreshDisc();
            };
            HandleCreated += delegate { Theme.TitleBar(this, settings.Dark); };
            Shown += delegate { ActiveControl = album.Tracks.Count > 0 ? (Control)list : drop; };

            ApplyTheme();
            ApplyTexts();
            ShowSide(settings.OptionsOpen ? "options" : "");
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

            nameLabel.SetBounds(24, 19, 100, 20);
            nameField.SetBounds(126, 13, 250, 30);
            nameBox.MaxLength = CdText.MaxLength;
            nameBox.TextChanged += delegate { if (!loading) album.Title = nameBox.Text; };

            list.SetBounds(24, 48, 352, 206);
            list.Changed += delegate { ShowList(); };
            list.FilesDropped += delegate(string[] paths, int before) { AddPaths(paths, before); };
            list.SortRequested += delegate(string key, bool descending) { album.SortBy(key, descending); ShowList(); };

            addButton.SetBounds(24, 260, 116, 28);
            foreach (RoundButton b in new RoundButton[] { addButton, sortButton, clearButton }) b.Font = new Font("Segoe UI", 9f);
            sortButton.SetBounds(146, 260, 104, 28);
            clearButton.SetBounds(256, 260, 120, 28);
            addButton.Click += delegate { ChooseFiles(); };
            sortButton.Click += delegate { album.SortByName(); list.ClearSort(); ShowList(); };
            clearButton.Click += delegate { album.Clear(); ShowList(); };

            capBar.SetBounds(24, 294, 352, 26);
            capBar.Font = new Font("Segoe UI", 9f);
        }

        void BuildBottom()
        {
            driveLabel.SetBounds(24, 334, 200, 20);

            drives.SetBounds(24, 356, 352, 32);
            drives.SelectedIndexChanged += delegate { RefreshDisc(); };

            card.SetBounds(24, 396, 352, 62);
            card.ActionClicked += delegate { if (cardAction == "trim") TrimAllSilence(); };

            burn.SetBounds(24, 468, 256, 40);
            burn.Primary = true;
            burn.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            burn.Cursor = Cursors.Hand;
            burn.Click += delegate { OnBurn(); };

            gear.SetBounds(336, 468, 40, 40);
            gear.Glyph = ""; // settings gear
            gear.GlyphSize = 14f;
            gear.Click += delegate { ToggleOptions(); };

            historyButton.SetBounds(288, 468, 40, 40);
            historyButton.Glyph = "\uE81C"; // history clock
            historyButton.GlyphSize = 14f;
            historyButton.Click += delegate { ShowHistory(); };
        }

        void BuildOptions()
        {
            options.SetBounds(MainWidth, 0, OptionsWidth, WindowHeight);
            options.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen line = new Pen(T.Border))
                {
                    e.Graphics.DrawLine(line, 0, 16, 0, WindowHeight - 16);
                    e.Graphics.DrawLine(line, 24, 318, OptionsWidth - 24, 318);
                }
            };

            optionsTitle.SetBounds(24, 18, 200, 24);
            optionsTitle.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            closeOptions.SetBounds(250, 16, 28, 28);
            closeOptions.Glyph = ""; // close cross
            closeOptions.GlyphSize = 9f;
            closeOptions.Outlined = false;
            closeOptions.Click += delegate { ToggleOptions(); };

            int y = 56;
            foreach (Label label in new Label[] { speedLabel, gapLabel, languageLabel, themeLabel })
            {
                label.SetBounds(24, y, 230, 20);
                y += 64;
            }
            speedBox.SetBounds(24, 78, 252, 30);
            gapBox.SetBounds(24, 142, 252, 30);
            languageBox.SetBounds(24, 206, 252, 30);
            themeBox.SetBounds(24, 270, 252, 30);

            Label[] toggleLabels = { cdTextLabel, verifyLabel, testLabel, autoBurnLabel, ejectLabel };
            Toggle[] toggles = { cdTextBox, verifyBox, testBox, autoBurnBox, ejectBox };
            for (int i = 0; i < toggles.Length; i++)
            {
                toggleLabels[i].SetBounds(i == 3 ? 40 : 24, 330 + i * 29, 200, 22); // the auto-burn row belongs to the test run, so it is indented
                toggleLabels[i].TextAlign = ContentAlignment.MiddleLeft;
                toggles[i].SetBounds(240, 331 + i * 29, 36, 20);
                Toggle toggle = toggles[i];
                toggleLabels[i].Click += delegate { if (toggle.Enabled) toggle.Checked = !toggle.Checked; };
                toggleLabels[i].Cursor = Cursors.Hand;
            }

            foreach (Control c in new Control[] { speedLabel, gapLabel, languageLabel, themeLabel, cdTextLabel, verifyLabel, testLabel, autoBurnLabel, ejectLabel })
            {
                InfoIcon icon = new InfoIcon();
                infos[c] = icon;
                options.Controls.Add(icon);
            }

            loading = true;
            cdTextBox.Checked = settings.CdText;
            verifyBox.Checked = settings.Verify;
            testBox.Checked = settings.TestFirst;
            autoBurnBox.Checked = settings.AutoBurn;
            ejectBox.Checked = settings.Eject;
            loading = false;

            speedBox.SelectedChanged += delegate { if (!loading) { settings.Speed = Settings.Speeds[speedBox.SelectedIndex]; settings.Save(); } };
            gapBox.SelectedChanged += delegate { if (!loading) { settings.GapSeconds = gapBox.SelectedIndex; settings.Save(); UpdateCapacity(); UpdateStatus(); } };
            languageBox.SelectedChanged += delegate
            {
                if (loading) return;
                settings.Language = languageBox.SelectedIndex == 1 ? "tr" : "en";
                settings.Save();
                L.Turkish = settings.Language == "tr";
                ApplyTexts();
            };
            themeBox.SelectedChanged += delegate
            {
                if (loading) return;
                settings.Dark = themeBox.SelectedIndex == 1;
                settings.Save();
                ApplyTheme();
            };
            cdTextBox.CheckedChanged += delegate { if (!loading) { settings.CdText = cdTextBox.Checked; settings.Save(); } };
            verifyBox.CheckedChanged += delegate { if (!loading) { settings.Verify = verifyBox.Checked; settings.Save(); } };
            testBox.CheckedChanged += delegate { ShowAutoBurn(); if (!loading) { settings.TestFirst = testBox.Checked; settings.Save(); } };
            autoBurnBox.CheckedChanged += delegate { if (!loading) { settings.AutoBurn = autoBurnBox.Checked; settings.Save(); } };
            ejectBox.CheckedChanged += delegate { if (!loading) { settings.Eject = ejectBox.Checked; settings.Save(); } };

            // labels as wide as their text, so the info icon right after them is never covered
            foreach (Label label in new Label[] { speedLabel, gapLabel, languageLabel, themeLabel, cdTextLabel, verifyLabel, testLabel, autoBurnLabel, ejectLabel })
                label.AutoSize = true;

            options.Controls.AddRange(new Control[] {
                optionsTitle, closeOptions, speedLabel, speedBox, gapLabel, gapBox, languageLabel, languageBox, themeLabel, themeBox,
                cdTextLabel, cdTextBox, verifyLabel, verifyBox, testLabel, testBox, autoBurnLabel, autoBurnBox, ejectLabel, ejectBox, shortcutsButton });
            shortcutsButton.SetBounds(24, 482, 252, 30);
            shortcutsButton.Font = new Font("Segoe UI", 9f);
            shortcutsButton.Click += delegate { ShowShortcuts(); };
        }

        // "Burn without asking" only means something when there is a test run.
        void ShowAutoBurn()
        {
            autoBurnBox.Enabled = testBox.Checked;
            autoBurnLabel.ForeColor = testBox.Checked ? T.Text : T.Faint;
            autoBurnLabel.Cursor = testBox.Checked ? Cursors.Hand : Cursors.Default;
        }

        void ToggleOptions()
        {
            settings.OptionsOpen = !options.Visible;
            settings.Save();
            ShowSide(settings.OptionsOpen ? "options" : "");
        }

        /// <summary>The column on the right shows the options, the trim panel, or nothing.</summary>
        void ShowSide(string which)
        {
            if (which != "trim") TrimCache.Stop();
            options.Visible = which == "options";
            trimPanel.Visible = which == "trim";
            ClientSize = new Size(which.Length > 0 ? MainWidth + OptionsWidth : MainWidth, WindowHeight);
            gear.Pressed = which == "options";
            gear.Invalidate();
        }

        void ShowShortcuts()
        {
            using (ShortcutsWindow window = new ShortcutsWindow(T)) window.ShowDialog(this);
        }

        void ShowHistory()
        {
            if (busy) return;
            BurnRecord chosen = null;
            using (HistoryWindow window = new HistoryWindow(T, Settings.HistoryPath))
                if (window.ShowDialog(this) == DialogResult.OK) chosen = window.ToLoad;
            if (chosen != null) LoadFromHistory(chosen);
        }

        /// <summary>Puts a burned disc's list back: its files in disc order, with the titles, artists and cuts it was burned with.</summary>
        void LoadFromHistory(BurnRecord record)
        {
            if (busy || analyzing) return;
            if (album.Tracks.Count > 0)
            {
                string question = string.Format(L.S("Replace the current list with \"{0}\"?", "Şu anki liste \"{0}\" ile değiştirilsin mi?"),
                                                HistoryWindow.DiscName(record));
                if (MessageBox.Show(this, question, "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.Yes)
                    return;
            }

            List<TrackInfo> found = new List<TrackInfo>();
            int missing = 0;
            foreach (BurnedTrack b in record.Tracks)
            {
                if (b.Path.Length == 0 || !File.Exists(b.Path)) { missing++; continue; }
                TrackInfo t;
                try { t = AlbumScanner.ScanFile(b.Path); }
                catch (IOException) { missing++; continue; }
                catch (UnauthorizedAccessException) { missing++; continue; }
                t.Title = b.Title;
                t.Artist = b.Artist;
                if (b.TrimStart + b.TrimEnd < t.CdSamples) // the file may have changed since
                {
                    t.TrimStart = b.TrimStart;
                    t.TrimEnd = b.TrimEnd;
                }
                t.FadeOut = b.FadeOut;
                found.Add(t);
            }

            album.Clear();
            album.Add(found);
            if (found.Count > 0)
            {
                album.Title = record.Title;
                album.Artist = record.Artist;
            }
            list.ClearSort();
            ShowList();
            if (found.Count == 0)
                SetStatus(L.S("None of that disc's files were found. They may have been moved or deleted.",
                              "Bu diskin dosyalarının hiçbiri bulunamadı. Taşınmış ya da silinmiş olabilirler."), T.Danger);
            else if (missing > 0)
                SetStatus(string.Format(L.S("{0} of {1} files were not found (moved or deleted); the rest are in the list.",
                                            "{1} dosyadan {0} tanesi bulunamadı (taşınmış ya da silinmiş); kalanlar listede."),
                                        missing, record.Tracks.Count), T.Danger);
            else
                list.Select(0);
        }

        // Adds a burned disc to the history. A failure to save must never spoil the result of the burn.
        void RecordBurn(BurnResult result)
        {
            if (dryRun || burning == null) return;
            bool written = result.Ok || result.Problem == "verify";
            if (!written) return;
            string outcome = result.Verify == null ? "ok" : result.Ok ? "verified" : "mismatch";
            try { BurnHistory.Add(Settings.HistoryPath, BurnRecord.FromAlbum(burning, DateTime.Now, outcome, running != null ? running.GapSeconds : 0)); }
            catch (Exception) { }
            burning = null;
        }

        void OpenTrim(int index)
        {
            if (busy || analyzing || index < 0 || index >= album.Tracks.Count) return;
            trimPanel.Open(album.Tracks[index], index + 1);
            ShowSide("trim");
        }

        void CloseTrim()
        {
            ShowSide(settings.OptionsOpen ? "options" : "");
        }

        // Finds the silence at both ends of every track that wasn't trimmed by hand, and cuts it.
        void TrimAllSilence()
        {
            if (busy || analyzing || album.Tracks.Count == 0) return;
            analyzing = true;
            List<TrackInfo> tracks = new List<TrackInfo>(album.Tracks);
            long before = album.TotalSectors;
            foreach (Control c in new Control[] { list, addButton, sortButton, clearButton, drop }) c.Enabled = false;
            note.Text = "";
            progress = 0;
            SetStatus(L.S("Looking for silence…", "Sessizlik aranıyor…"), T.Text);
            ThreadPool.QueueUserWorkItem(delegate
            {
                long[] starts = new long[tracks.Count], ends = new long[tracks.Count];
                bool[] found = new bool[tracks.Count];
                for (int i = 0; i < tracks.Count; i++)
                {
                    int done = i;
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            progress = (double)done / tracks.Count;
                            SetStatus(L.S("Looking for silence… ", "Sessizlik aranıyor… ") + (done + 1) + " / " + tracks.Count, T.Text);
                        });
                    }
                    catch (InvalidOperationException) { return; }
                    if (tracks[i].Trimmed) continue; // keep what was cut by hand
                    Waveform w = TrimCache.Analyze(tracks[i]);
                    if (w == null) continue;
                    Trim.FindSilence(w, out starts[i], out ends[i]);
                    found[i] = true;
                    if (tracks[i].SampleRate == 44100) tracks[i].Samples = w.Frames;
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        for (int i = 0; i < tracks.Count; i++)
                        {
                            if (!found[i]) continue;
                            tracks[i].TrimStart = starts[i];
                            tracks[i].TrimEnd = ends[i];
                        }
                        analyzing = false;
                        progress = -1;
                        foreach (Control c in new Control[] { list, addButton, sortButton, clearButton, drop }) c.Enabled = true;
                        ShowList();
                        long saved = Math.Max(0, before - album.TotalSectors);
                        SetStatus(saved > 0
                            ? string.Format(L.S("Silence trimmed: {0} minutes saved.", "Sessizlik kırpıldı: {0} dakika kazanıldı."), Time(saved))
                            : L.S("No silence worth trimming was found.", "Kırpmaya değer bir sessizlik bulunamadı."),
                            saved > 0 && DiscSectors() >= NeededSectors() ? T.Success : T.Text);
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        /// <summary>
        /// The status card shows one thing at a time: while burning, the progress; after a result or a problem, that
        /// message first; otherwise the disc first and the status under it.
        /// </summary>
        void RefreshCard()
        {
            Theme t = T;
            if (busy || analyzing)
            {
                card.Action = "";
                card.SetState(StatusCard.Kind.Neutral, status.Text, note.Text);
                card.Progress = progress;
                return;
            }
            card.Progress = -1;
            bool tooLong = album.Tracks.Count > 0 && DiscSectors() < NeededSectors();
            cardAction = tooLong ? "trim" : "";
            card.Action = tooLong ? L.S("Trim silence", "Sessizliği kırp") : "";

            bool statusLoud = status.ForeColor == t.Danger || status.ForeColor == t.Success;
            StatusCard.Kind kind = StatusCard.Kind.Neutral;
            if (discLabel.ForeColor == t.Danger || status.ForeColor == t.Danger) kind = StatusCard.Kind.Danger;
            else if (status.ForeColor == t.Success || (disc.Kind == DiscKind.Blank && discLabel.ForeColor == t.Success)) kind = StatusCard.Kind.Success;

            string first = statusLoud || discLabel.Text.Length == 0 ? status.Text : discLabel.Text;
            string second = statusLoud || discLabel.Text.Length == 0 ? discLabel.Text : status.Text;
            if (note.Text.Length > 0) second = second.Length > 0 ? second + " " + note.Text : note.Text;
            if (first.Length == 0) { first = second; second = ""; }
            card.SetState(kind, first, second);
        }

        /// <summary>Colours every control for the light or dark theme.</summary>
        void ApplyTheme()
        {
            Theme t = T;
            BackColor = t.Back;
            ForeColor = t.Text;
            options.BackColor = t.Back;
            foreach (Label l in new Label[] { nameLabel, driveLabel })
                l.ForeColor = t.Muted;
            foreach (Label l in new Label[] { optionsTitle, speedLabel, gapLabel, languageLabel, themeLabel, cdTextLabel, verifyLabel, testLabel, ejectLabel })
                l.ForeColor = t.Text;
            ShowAutoBurn();
            foreach (Widget w in new Widget[] { nameField, addButton, sortButton, clearButton, burn })
                w.SetTheme(t);
            drop.Theme = t;
            drop.Invalidate();
            list.SetTheme(t);
            capBar.SetTheme(t);
            foreach (Widget w in new Widget[] { shortcutsButton, drives, card, gear, historyButton, closeOptions, speedBox, gapBox, languageBox, themeBox, cdTextBox, verifyBox, testBox, autoBurnBox, ejectBox })
                w.SetTheme(t);
            gear.Pressed = settings.OptionsOpen;
            foreach (InfoIcon icon in infos.Values) icon.SetTheme(t);
            trimPanel.SetTheme(t);
            Theme.TitleBar(this, t.Dark);
            if (!checking && !busy) ShowDisc();
            UpdateStatus();
            RefreshCard();
            Invalidate(true);
        }

        /// <summary>Sets every text in the current language; called at start and when the language changes.</summary>
        void ApplyTexts()
        {
            Text = dryRun ? L.S("Platter (test run)", "Platter (deneme)") : "Platter";
            nameLabel.Text = L.S("Disc name", "Disk adı");
            list.SetHeaders(L.S("Track", "Şarkı"), L.S("Artist", "Sanatçı"), L.S("Time", "Süre"));
            addButton.Text = L.S("+ Add files", "+ Dosya ekle");
            sortButton.Text = L.S("Sort A-Z", "A-Z sırala");
            clearButton.Text = L.S("Clear list", "Listeyi temizle");
            driveLabel.Text = L.S("Drive", "Sürücü");
            tips.SetToolTip(gear, L.S("Options", "Seçenekler"));
            tips.SetToolTip(historyButton, L.S("Burn history  (Ctrl+H)", "Yazdırma geçmişi  (Ctrl+H)"));
            tips.SetToolTip(closeOptions, L.S("Close options", "Seçenekleri kapat"));
            if (!busy) burn.Text = L.S("Burn", "Yaz");

            optionsTitle.Text = L.S("Options", "Seçenekler");
            shortcutsButton.Text = L.S("Keyboard and mouse shortcuts  (F1)", "Klavye ve fare kısayolları  (F1)");
            speedLabel.Text = L.S("Disc write speed", "Diske yazma hızı");
            gapLabel.Text = L.S("Pause between tracks", "Parçalar arası geçiş süresi");
            languageLabel.Text = L.S("App language", "Uygulama dili");
            themeLabel.Text = L.S("Appearance", "Görünüm");
            cdTextLabel.Text = L.S("Track titles (CD-Text)", "Şarkı isimleri (CD-Text)");
            verifyLabel.Text = L.S("Verify after burning", "Yazınca doğrula");
            testLabel.Text = L.S("Test run first", "Önce deneme yazması");
            autoBurnLabel.Text = L.S("Then burn without asking", "Sonra sormadan yaz");
            ejectLabel.Text = L.S("Eject when done", "Bitince CD'yi çıkar");

            Explain(speedLabel, L.S(
                "How fast the CD is written. Slower burns are read more reliably by old or fussy players; faster burns take less time. 10x is a good balance.",
                "CD'nin ne kadar hızlı yazılacağı. Yavaş yazılan diskler eski ya da hassas çalarlarda daha iyi okunur; hızlı yazma daha kısa sürer. 10x çoğu durumda iyi bir denge."));
            Explain(gapLabel, L.S(
                "Seconds of silence added between tracks. 0 lets live albums and mixes flow without a break. The silence also takes up space on the disc.",
                "Şarkıların arasına eklenen sessizlik, saniye olarak. 0, canlı albümlerde ve mix'lerde şarkıların kesintisiz akmasını sağlar. Sessizlik de diskte yer kaplar."));
            Explain(languageLabel, L.S(
                "The language of Platter's own buttons and messages. It doesn't change the titles written to the disc.",
                "Platter'ın düğme ve mesaj dili. Diske yazılan şarkı adlarını değiştirmez."));
            Explain(themeLabel, L.S(
                "Light or dark colours. At first it follows the Windows setting.",
                "Açık ya da koyu renkler. İlk açılışta Windows'un ayarına göre seçilir."));
            Explain(cdTextLabel, L.S(
                "Writes the disc name, artists and track titles to the disc. Players that support CD-Text (many car stereos and hi-fis) show them; others show track numbers. Accents are simplified (é becomes e).",
                "Disk adını, sanatçıları ve şarkı adlarını diske yazar. CD-Text destekleyen çalarlar (birçok araba teybi ve müzik seti) bunları gösterir; diğerleri parça numarası gösterir. Türkçe harfler sadeleşir (ş, s olur)."));
            Explain(verifyLabel, L.S(
                "When burning is done, reads the whole disc back and compares it with your files byte by byte. Takes a few minutes, but you know right away if the disc is bad.",
                "Yazma bitince diskin tamamını geri okuyup dosyalarınla bayt bayt karşılaştırır. Birkaç dakika sürer ama hatalı bir diski hemen anlarsın."));
            Explain(testLabel, L.S(
                "Rehearses the whole burn with the laser off before the real one. If something is wrong, the disc stays blank instead of being wasted. When it goes well, Platter asks before burning. Doubles the time.",
                "Gerçek yazmadan önce her şeyi lazer kapalıyken prova eder. Bir sorun çıkarsa disk boş kalır, çöpe gitmez. Sorunsuz biterse yazmadan önce sorar. Süreyi iki katına çıkarır."));
            Explain(autoBurnLabel, L.S(
                "After a good test run, starts the real burn right away instead of asking. Turn it on when you won't be at the computer. A failed test run never burns.",
                "Deneme sorunsuz biterse sormadan hemen gerçek yazmaya geçer. Bilgisayarın başında olmayacaksan aç. Deneme başarısız olursa asla yazmaz."));
            Explain(ejectLabel, L.S(
                "Opens the drive's tray when everything is finished.",
                "İş bitince sürücünün tepsisini açar."));

            loading = true;
            speedBox.SetItems(new string[] { L.S("Auto", "Oto"), "4x", "8x", "10x", "16x", "24x" }, Math.Max(0, Array.IndexOf(Settings.Speeds, settings.Speed)));
            string[] gaps = new string[Settings.MaxGap + 1];
            gaps[0] = L.S("0 s", "0 sn");
            for (int i = 1; i <= Settings.MaxGap; i++) gaps[i] = i.ToString();
            gapBox.SetItems(gaps, Math.Max(0, Math.Min(Settings.MaxGap, settings.GapSeconds)));
            languageBox.SetItems(new string[] { "English", "Türkçe" }, settings.Language == "tr" ? 1 : 0);
            themeBox.SetItems(new string[] { L.S("Light", "Açık"), L.S("Dark", "Koyu") }, settings.Dark ? 1 : 0);
            loading = false;

            trimPanel.ApplyTexts();
            drop.Title = L.S("Drop music here", "Müzikleri buraya bırak");
            drop.Subtitle = L.S("a folder or single files · or click to choose a folder", "klasör ya da tek tek dosya · ya da tıklayıp klasör seç");
            drop.Invalidate();
            list.Invalidate();
            UpdateCapacity();
            UpdateStatus();
            if (!checking && !busy) ShowDisc();
            RefreshCard();
        }

        // Puts the setting's description on its info icon and on the setting itself.
        void Explain(Control setting, string text)
        {
            InfoIcon icon = infos[setting];
            Size size = TextRenderer.MeasureText(setting.Text, setting.Font);
            icon.Location = new Point(setting.Left + size.Width + 2, setting.Top + (setting.Height - icon.Height) / 2);
            icon.BringToFront();
            tips.SetToolTip(icon, text);
            tips.SetToolTip(setting, text);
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
                SetStatus(L.S("Couldn't read that folder.", "Bu klasör okunamadı."), T.Danger);
                return;
            }

            int added = album.Add(found, index);
            ShowList();
            if (found.Count == 0)
                SetStatus(L.S("No music files Platter can read there.", "Orada Platter'ın okuyabildiği bir müzik dosyası yok."), T.Danger);
            else if (added == 0)
                SetStatus(L.S("Those tracks are already in the list.", "Bu parçalar zaten listede."), T.Text);
            else
                list.Select(Math.Min(index, album.Tracks.Count - 1));
        }

        /// <summary>Shows the list (or the drop box when it is empty) and everything that depends on it.</summary>
        void ShowList()
        {
            resultShown = false;
            if (album.Tracks.Count == 0) album.Clear();
            if (trimPanel.Visible && !album.Tracks.Contains(trimPanel.Track)) CloseTrim(); // the track being trimmed was removed
            bool has = album.Tracks.Count > 0;
            drop.Visible = !has;
            foreach (Control c in new Control[] { nameLabel, nameBox, list, addButton, sortButton, clearButton, capBar })
                c.Visible = has;

            list.Display(album);
            loading = true;
            if (!album.TitleChosen || nameBox.Text != album.Title) nameBox.Text = album.Title;
            loading = false;
            UpdateCapacity();
            UpdateStatus();
        }

        // Sectors the list needs on the disc: the tracks, the 2 seconds before track 1, and pauses when they are on.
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

        // One sentence: "18 tracks, 81:29 minutes in total, 1:33 minutes over the limit".
        void UpdateCapacity()
        {
            if (album.Tracks.Count == 0) return;
            long needed = NeededSectors(), room = DiscSectors(), left = room - needed;
            int n = album.Tracks.Count;
            string first = string.Format(L.S(n == 1 ? "{0} track, {1} minutes in total, " : "{0} tracks, {1} minutes in total, ",
                                             "{0} parça, toplam {1} dakika, "), n, Time(album.TotalSectors));
            string second = left >= 0
                ? string.Format(L.S("{0} minutes of space left", "daha {0} dakika alanın var"), Time(left))
                : string.Format(L.S("{0} minutes over the limit", "{0} dakika limitin üstünde"), Time(left));
            capBar.SetText(first, second);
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
            if (busy || resultShown) return;
            if (album.Tracks.Count == 0) { SetStatus("", T.Text); return; }

            string problems = Problems(album);
            if (problems.Length > 0) { SetStatus(problems, T.Danger); return; }

            if (Tools.CdrecordMissing)
            {
                SetStatus(MissingTool(), T.Danger);
                return;
            }

            long left = DiscSectors() - NeededSectors();
            if (left < 0)
                SetStatus(L.S("Trim the silence at the ends of the tracks, or remove a track.", "Şarkıların başındaki ve sonundaki sessizliği kırp ya da bir parça çıkar."), T.Danger);
            else if (disc.Kind == DiscKind.Blank)
                SetStatus(L.S("Ready to burn.", "Yazmaya hazır."), T.Text);
            else
                SetStatus(L.S("The list is fine. Insert a blank CD-R.", "Liste uygun. Boş bir CD-R tak."), T.Text);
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
            if (Tools.CdrecordMissing) { disc = new DiscStatus(); ShowDisc(); UpdateCapacity(); UpdateStatus(); return; }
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
            discLabel.ForeColor = T.Muted;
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
            discLabel.ForeColor = T.Danger;
            if (Tools.CdrecordMissing)
            {
                discLabel.Text = "";
                return;
            }
            switch (disc.Kind)
            {
                case DiscKind.Blank:
                    discLabel.ForeColor = T.Success;
                    discLabel.Text = L.S("Blank ", "Boş ") + disc.MediaType + " · " + disc.FreeMinutes + L.S(" min free", " dk boş");
                    break;
                case DiscKind.NoDisc:
                    discLabel.ForeColor = T.Muted;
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
                        discLabel.Text = MissingTool();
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

        // Only a development build made without tools\cdrecord can get here; a release carries cdrecord inside.
        static string MissingTool()
        {
            return L.S("This copy of Platter has no CD writing tool (cdrecord). Download Platter from its releases page.",
                       "Bu Platter kopyasında CD yazma aracı (cdrecord) yok. Platter'ı sürümler sayfasından indir.");
        }

        void OnBurn()
        {
            if (busy || checking) return;
            resultShown = false;
            if (Tools.CdrecordMissing) { SetStatus(MissingTool(), T.Danger); return; }
            note.Text = "";
            if (album.Tracks.Count == 0) { SetStatus(L.S("Add some music first.", "Önce müzik ekle."), T.Text); return; }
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
                : settings.TestFirst
                ? string.Format(L.S("Burn {0}({1} tracks, {2}) to {3}?\n\nFirst a test run with the laser off, which leaves the disc blank if anything is wrong. ",
                                    "{0}({1} parça, {2}) {3} sürücüsüne yazılsın mı?\n\nÖnce lazer kapalı bir deneme yapılır; bir sorun çıkarsa disk boş kalır. "),
                                name, album.Tracks.Count, Time(album.TotalSectors), drive.Letter)
                  + (settings.AutoBurn
                     ? L.S("If it goes well, the real burn starts right away; that can't be undone.", "Sorunsuz biterse gerçek yazma hemen başlar; bu geri alınamaz.")
                     : L.S("If it goes well, Platter asks you before the real burn.", "Sorunsuz biterse gerçek yazmadan önce sana sorulur."))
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
            burning = snapshot;

            BurnOptions o = new BurnOptions();
            o.Speed = settings.Speed;
            o.CdText = settings.CdText;
            o.GapSeconds = settings.GapSeconds;
            o.TestFirst = settings.TestFirst;
            o.Verify = settings.Verify && !dryRun;
            o.Eject = settings.Eject && !dryRun;
            o.Dummy = dryRun;
            running = o;
            phase = "prepare";
            bool autoBurn = settings.AutoBurn;

            SetBusy(true, L.S("Preparing tracks…", "Parçalar hazırlanıyor…"), 0);
            ThreadPool.QueueUserWorkItem(delegate
            {
                BurnResult result = Burner.Run(snapshot, drive, o, delegate(BurnProgress p)
                {
                    try { BeginInvoke((MethodInvoker)delegate { ShowProgress(p); }); }
                    catch (InvalidOperationException) { }
                }, delegate
                {
                    // The rehearsal went well: the real burn starts only when the person says so, or chose not to be asked.
                    if (autoBurn) return true;
                    bool go = false;
                    try { Invoke((MethodInvoker)delegate { go = AskBurnAfterTest(); }); }
                    catch (InvalidOperationException) { }
                    return go;
                });
                try { BeginInvoke((MethodInvoker)delegate { FinishBurn(result); }); }
                catch (InvalidOperationException) { }
            });
        }

        bool AskBurnAfterTest()
        {
            SetBusy(true, L.S("The test run went well. Waiting for you…", "Deneme sorunsuz bitti. Seni bekliyor…"), 1);
            DialogResult answer = MessageBox.Show(this,
                L.S("The test run with the laser off went well. Burn the disc now?",
                    "Lazer kapalı deneme sorunsuz bitti. Şimdi diske yazılsın mı?"),
                "Platter", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
            return answer == DialogResult.Yes;
        }

        void ShowProgress(BurnProgress p)
        {
            if (!busy) return;
            phase = p.Phase;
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
            RecordBurn(result);
            if (result.Ok)
            {
                if (dryRun)
                    SetStatus(L.S("Test run finished. Nothing was written.", "Deneme bitti. Diske hiçbir şey yazılmadı."), T.Success);
                else if (result.Verify != null)
                    SetStatus(L.S("Done. The disc matches your files.", "Bitti. Disk dosyalarınla birebir aynı."), T.Success);
                else
                    SetStatus(L.S("Done. Your CD is ready.", "Bitti. CD'n hazır."), T.Success);
                resultShown = true;
                note.Text = running != null && running.Eject ? L.S("The tray was opened.", "Sürücü tepsisi açıldı.") : "";
                RefreshDisc();
                return;
            }

            if (result.Problem == "stopped")
            {
                SetStatus(L.S("Stopped after the test run. Nothing was written; the disc is still blank.",
                              "Denemeden sonra durduruldu. Diske hiçbir şey yazılmadı, disk hâlâ boş."), T.Text);
                resultShown = true;
                RefreshDisc();
                return;
            }

            string text;
            switch (result.Problem)
            {
                case "tools": text = MissingTool(); break;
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
            SetStatus(text, T.Danger);
            resultShown = true;
            if (result.Detail.Length > 0)
                MessageBox.Show(this, text + "\n\n" + result.Detail, "Platter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            RefreshDisc();
        }

        // While busy the window shows progress and ignores everything else.
        void SetBusy(bool on, string text, double fraction)
        {
            busy = on;
            foreach (Control c in new Control[] { drop, nameBox, list, addButton, sortButton, clearButton, options, trimPanel })
                c.Enabled = !on;
            drives.Enabled = !on && drives.Items.Count > 0 && drives.Items[0] is DriveItem;
            burn.Cursor = on ? Cursors.Default : Cursors.Hand; // stays enabled so it keeps readable; OnBurn ignores clicks while busy
            burn.Text = on ? L.S("Burning…", "Yazılıyor…") : L.S("Burn", "Yaz");
            gear.Enabled = !on;
            historyButton.Enabled = !on;
            progress = on ? fraction : -1;
            if (on)
            {
                note.Text = L.S("Don't unplug the drive or let the computer sleep.", "Sürücüyü çıkarma, bilgisayarı uykuya alma.");
                SetStatus(text, T.Text);
            }
            RefreshCard();
        }
    }
}
