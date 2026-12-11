using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// The track's waveform with two handles: the grey parts at either end are cut. The mouse wheel zooms around the
    /// pointer, Shift+wheel (or the wheel when fully zoomed in) scrolls sideways.
    /// </summary>
    public class WaveView : Widget
    {
        const long MinView = 44100 * 2; // the closest zoom shows two seconds

        Waveform wave;
        long start, end;           // CD samples cut at each end
        long viewStart, viewFrames; // the visible stretch
        int dragging;              // 0 none, 1 start handle, 2 end handle
        public bool FadeOut;

        public event EventHandler Changed;
        /// <summary>Raised when zooming or scrolling changed the visible stretch.</summary>
        public event EventHandler ViewChanged;

        public WaveView()
        {
            SetStyle(ControlStyles.Selectable, true);
            Cursor = Cursors.Default;
        }

        public void SetWave(Waveform w, long cutStart, long cutEnd)
        {
            wave = w;
            start = cutStart;
            end = cutEnd;
            viewStart = 0;
            viewFrames = w == null ? 0 : w.Frames;
            Invalidate();
            RaiseView();
        }

        public long CutStart { get { return start; } }
        public long CutEnd { get { return end; } }
        public long ViewStart { get { return viewStart; } }
        public long ViewEnd { get { return viewStart + viewFrames; } }
        public bool Zoomed { get { return wave != null && viewFrames < wave.Frames; } }

        public void SetCuts(long cutStart, long cutEnd)
        {
            if (wave == null) return;
            long min = 44100; // keep at least a second
            start = Math.Max(0, Math.Min(wave.Frames - min, cutStart));
            end = Math.Max(0, Math.Min(wave.Frames - start - min, cutEnd));
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        float X(long frame)
        {
            if (wave == null || viewFrames <= 0) return 0;
            return 6 + (Width - 12) * (float)(frame - viewStart) / viewFrames;
        }

        long Frame(int x)
        {
            if (wave == null) return 0;
            double f = viewStart + (double)(x - 6) / (Width - 12) * viewFrames;
            return (long)Math.Max(0, Math.Min(wave.Frames, f));
        }

        void SetView(long from, long frames)
        {
            if (wave == null) return;
            frames = Math.Max(Math.Min(MinView, wave.Frames), Math.Min(wave.Frames, frames));
            from = Math.Max(0, Math.Min(wave.Frames - frames, from));
            if (from == viewStart && frames == viewFrames) return;
            viewStart = from;
            viewFrames = frames;
            Invalidate();
            RaiseView();
        }

        void RaiseView()
        {
            if (ViewChanged != null) ViewChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Form form = FindForm();
            if (form != null && form.ContainsFocus && !(form.ActiveControl is TextBox)) Focus(); // so the wheel reaches us
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (wave == null || !Enabled) return;
            int steps = e.Delta / 120;
            if (steps == 0) steps = Math.Sign(e.Delta);
            bool pan = (ModifierKeys & Keys.Shift) != 0;
            if (pan)
            {
                SetView(viewStart - steps * viewFrames / 8, viewFrames);
                return;
            }
            long anchor = Frame(e.X);
            double factor = Math.Pow(0.75, steps); // wheel up zooms in
            long frames = (long)(viewFrames * factor);
            double rel = (double)(anchor - viewStart) / Math.Max(1, viewFrames);
            SetView(anchor - (long)(rel * frames), frames);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (wave == null || !Enabled) return;
            float a = X(start), b = X(wave.Frames - end);
            dragging = Math.Abs(e.X - a) <= Math.Abs(e.X - b) ? 1 : 2;
            OnMouseMove(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (wave == null) return;
            float a = X(start), b = X(wave.Frames - end);
            Cursor = Math.Abs(e.X - a) < 8 || Math.Abs(e.X - b) < 8 || dragging != 0 ? Cursors.SizeWE : Cursors.Default;
            if (dragging == 1) SetCuts(Frame(e.X), end);
            else if (dragging == 2) SetCuts(start, wave.Frames - Frame(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = 0;
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (wave != null) SetView(0, wave.Frames); // double-click shows the whole track again
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ClearBack(g);
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Draw.Rounded(box, Draw.Radius))
            {
                using (SolidBrush b = new SolidBrush(theme.Surface)) g.FillPath(b, p);
                if (wave != null && wave.Peaks.Length > 0)
                {
                    g.SmoothingMode = SmoothingMode.None;
                    float mid = Height / 2f, half = Height / 2f - 8;
                    long keepTo = wave.Frames - end;
                    // Peaks in a soft colour, the average loudness (RMS) inside them in a stronger one: loud,
                    // compressed songs then still show their verses, choruses and drops instead of a solid block.
                    using (SolidBrush peakBrush = new SolidBrush(theme.Dark ? theme.Raised : theme.Track))
                    using (SolidBrush rmsBrush = new SolidBrush(theme.Muted))
                    using (SolidBrush fadeBrush = new SolidBrush(theme.Faint))
                    {
                        for (int x = 6; x < Width - 6; x++)
                        {
                            long f0 = Frame(x), f1 = Frame(x + 1);
                            int b0 = (int)(f0 / Waveform.BlockFrames), b1 = (int)Math.Max(b0 + 1, f1 / Waveform.BlockFrames);
                            float peak = 0;
                            double squares = 0;
                            int n = 0;
                            for (int i = b0; i < b1 && i < wave.Peaks.Length; i++)
                            {
                                peak = Math.Max(peak, wave.Peaks[i]);
                                if (i < wave.Rms.Length) { squares += wave.Rms[i] * wave.Rms[i]; n++; }
                            }
                            float rms = n > 0 ? (float)Math.Sqrt(squares / n) : 0;
                            float scale = 1f;
                            bool inside = f0 >= start && f0 < keepTo;
                            bool fading = FadeOut && inside && f0 > keepTo - Trim.FadeSeconds * 44100L;
                            if (fading) scale = (float)(keepTo - f0) / (Trim.FadeSeconds * 44100f);
                            float hp = Math.Max(1, peak * half * scale);
                            float hr = Math.Max(1, Math.Min(1f, rms * 1.4f) * half * scale);
                            g.FillRectangle(peakBrush, x, mid - hp, 1, hp * 2);
                            g.FillRectangle(fading ? fadeBrush : rmsBrush, x, mid - hr, 1, hr * 2);
                        }
                    }
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.SetClip(p);
                    using (SolidBrush shade = new SolidBrush(Color.FromArgb(theme.Dark ? 150 : 110, theme.Surface)))
                    {
                        g.FillRectangle(shade, 0, 0, Math.Max(0, X(start)), Height);
                        g.FillRectangle(shade, Math.Min(Width, X(keepTo)), 0, Width, Height);
                    }
                    if (Zoomed)
                    {
                        // where the visible stretch sits in the whole track
                        float bx = 8 + (Width - 16) * (float)viewStart / wave.Frames;
                        float bw = Math.Max(6, (Width - 16) * (float)viewFrames / wave.Frames);
                        using (SolidBrush track = new SolidBrush(theme.Border)) g.FillRectangle(track, 8, Height - 6, Width - 16, 3);
                        using (SolidBrush thumb = new SolidBrush(theme.Accent)) g.FillRectangle(thumb, bx, Height - 6, bw, 3);
                    }
                    g.ResetClip();
                    using (SolidBrush handle = new SolidBrush(theme.Accent))
                    {
                        foreach (float hx in new float[] { X(start), X(keepTo) })
                        {
                            if (hx < 0 || hx > Width) continue; // outside the zoomed view
                            g.FillRectangle(handle, hx - 1, 0, 2.5f, Height);
                            using (GraphicsPath knob = Draw.Rounded(new RectangleF(hx - 5, mid - 9, 10, 18), 3)) g.FillPath(handle, knob);
                        }
                    }
                }
                using (Pen pen = new Pen(Focused ? theme.Faint : theme.Border)) g.DrawPath(pen, p);
            }
        }
    }

    /// <summary>The right-hand column for cutting one track: waveform, start/end, listen, find silence, fade, apply.</summary>
    public class TrimPanel : Panel
    {
        readonly Label title = new Label();
        readonly IconButton close = new IconButton();
        readonly IconButton keys = new IconButton();
        readonly RoundButton shortcuts = new RoundButton();
        readonly Label subtitle = new Label();
        readonly WaveView wave = new WaveView();
        readonly Label zero = new Label(), full = new Label();
        readonly Label startLabel = new Label(), endLabel = new Label();
        readonly TextField startField = new TextField(), endField = new TextField();
        readonly RoundButton playStart = new RoundButton(), playEnd = new RoundButton();
        readonly RoundButton findSilence = new RoundButton(), reset = new RoundButton();
        readonly Label fadeLabel = new Label();
        readonly Toggle fadeBox = new Toggle();
        readonly InfoIcon fadeInfo = new InfoIcon();
        readonly Label result = new Label();
        readonly RoundButton apply = new RoundButton();
        readonly ToolTip tips;

        Theme theme = Theme.Light;
        TrackInfo track;
        Waveform shape;
        int number;
        bool updating;

        /// <summary>Raised after Apply changed the track.</summary>
        public event EventHandler Applied;
        public event EventHandler CloseRequested;
        /// <summary>Raised when Reset removed the track's cut; the panel stays open.</summary>
        public event EventHandler Reverted;
        public event EventHandler ShortcutsRequested;

        public TrimPanel(ToolTip sharedTips)
        {
            tips = sharedTips;
            title.SetBounds(24, 18, 220, 24);
            title.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            close.SetBounds(250, 16, 28, 28);
            close.Glyph = "";
            close.GlyphSize = 9f;
            close.Outlined = false;
            close.Click += delegate { TrimCache.Stop(); if (CloseRequested != null) CloseRequested(this, EventArgs.Empty); };
            keys.SetBounds(218, 16, 28, 28);
            keys.Glyph = "\uE765"; // keyboard
            keys.GlyphSize = 11f;
            keys.Outlined = false;
            keys.Click += delegate { if (ShortcutsRequested != null) ShortcutsRequested(this, EventArgs.Empty); };
            shortcuts.SetBounds(24, 468, 252, 30);
            shortcuts.Font = new Font("Segoe UI", 9f);
            shortcuts.Click += delegate { if (ShortcutsRequested != null) ShortcutsRequested(this, EventArgs.Empty); };
            subtitle.SetBounds(24, 44, 252, 20);

            wave.SetBounds(24, 72, 252, 96);
            wave.Changed += delegate { ShowCuts(); };
            wave.ViewChanged += delegate { ShowRange(); };
            zero.SetBounds(24, 170, 80, 16);
            full.SetBounds(196, 170, 80, 16);
            full.TextAlign = ContentAlignment.TopRight;

            startLabel.SetBounds(24, 196, 120, 18);
            endLabel.SetBounds(156, 196, 120, 18);
            startField.SetBounds(24, 216, 120, 30);
            endField.SetBounds(156, 216, 120, 30);
            foreach (TextField f in new TextField[] { startField, endField })
            {
                TextField field = f;
                field.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { ReadFields(); e.SuppressKeyPress = true; } };
                field.Box.LostFocus += delegate { ReadFields(); };
            }

            playStart.SetBounds(24, 258, 122, 30);
            playEnd.SetBounds(154, 258, 122, 30);
            findSilence.SetBounds(24, 294, 122, 30);
            reset.SetBounds(154, 294, 122, 30);
            playStart.Click += delegate { if (shape != null) TrimCache.Play(track, wave.CutStart, 5 * 44100L, false); };
            playEnd.Click += delegate
            {
                if (shape == null) return;
                long keepTo = shape.Frames - wave.CutEnd;
                TrimCache.Play(track, Math.Max(wave.CutStart, keepTo - 6 * 44100L), keepTo - Math.Max(wave.CutStart, keepTo - 6 * 44100L), fadeBox.Checked);
            };
            findSilence.Click += delegate
            {
                if (shape == null) return;
                long s, e;
                Trim.FindSilence(shape, out s, out e);
                wave.SetCuts(s, e);
            };
            reset.Click += delegate
            {
                // Reset takes the cut off the track at once, so the list shows it as untouched again.
                fadeBox.Checked = false;
                wave.SetCuts(0, 0);
                if (track != null && track.Trimmed)
                {
                    track.TrimStart = 0;
                    track.TrimEnd = 0;
                    track.FadeOut = false;
                    if (Reverted != null) Reverted(this, EventArgs.Empty);
                }
            };

            fadeLabel.SetBounds(24, 340, 210, 22);
            fadeLabel.AutoSize = true;
            fadeLabel.Cursor = Cursors.Hand;
            fadeLabel.Click += delegate { fadeBox.Checked = !fadeBox.Checked; };
            fadeBox.SetBounds(240, 341, 36, 20);
            fadeBox.CheckedChanged += delegate { wave.FadeOut = fadeBox.Checked; wave.Invalidate(); };

            result.SetBounds(24, 374, 252, 22);

            apply.SetBounds(24, 410, 252, 36);
            apply.Primary = true;
            apply.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            apply.Click += delegate { Apply(); };

            Controls.AddRange(new Control[] { title, close, keys, shortcuts, subtitle, wave, zero, full, startLabel, endLabel, startField, endField,
                                              playStart, playEnd, findSilence, reset, fadeLabel, fadeBox, fadeInfo, result, apply });
            Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen line = new Pen(theme.Border)) e.Graphics.DrawLine(line, 0, 16, 0, Height - 16);
            };
            ApplyTexts();
        }

        public TrackInfo Track { get { return track; } }

        public void SetTheme(Theme t)
        {
            theme = t;
            BackColor = t.Back;
            foreach (Label l in new Label[] { title, fadeLabel, result }) l.ForeColor = t.Text;
            foreach (Label l in new Label[] { subtitle, zero, full, startLabel, endLabel }) l.ForeColor = t.Muted;
            foreach (Widget w in new Widget[] { close, keys, shortcuts, wave, startField, endField, playStart, playEnd, findSilence, reset, fadeBox, apply }) w.SetTheme(t);
            fadeInfo.SetTheme(t);
            Invalidate(true);
        }

        public void ApplyTexts()
        {
            title.Text = L.S("Trim track", "Şarkıyı kes");
            startLabel.Text = L.S("Start", "Başlangıç");
            endLabel.Text = L.S("End", "Bitiş");
            playStart.Text = "▶  " + L.S("Play start", "Başı dinle");
            playEnd.Text = "▶  " + L.S("Play end", "Sonu dinle");
            findSilence.Text = L.S("Find silence", "Sessizliği bul");
            reset.Text = L.S("Reset", "Sıfırla");
            fadeLabel.Text = L.S("Fade out at the end (2 s)", "Sonda yumuşak geçiş (2 sn)");
            apply.Text = L.S("Apply", "Uygula");
            shortcuts.Text = L.S("Keyboard and mouse shortcuts  (F1)", "Klavye ve fare kısayolları  (F1)");
            string fadeText = L.S(
                "Lowers the volume to silence over the last 2 seconds, so a track cut in the middle of the music doesn't stop abruptly.",
                "Son 2 saniyede sesi yavaşça sıfıra indirir; müziğin ortasından kesilen bir şarkı aniden kopmaz.");
            fadeInfo.Location = new Point(fadeLabel.Left + TextRenderer.MeasureText(fadeLabel.Text, fadeLabel.Font).Width + 2, fadeLabel.Top + 3);
            tips.SetToolTip(fadeInfo, fadeText);
            tips.SetToolTip(fadeLabel, fadeText);
            tips.SetToolTip(keys, L.S("Shortcuts (F1)", "Kısayollar (F1)"));
            tips.SetToolTip(findSilence, L.S("Moves the handles to where the sound starts and ends.", "Tutamakları sesin başladığı ve bittiği yere koyar."));
            tips.SetToolTip(wave, L.S("Drag the orange handles; the dimmed parts are cut and your file is not changed. Scroll to zoom, Shift+scroll to move, double-click to see the whole track.", "Turuncu tutamakları sürükle; soluk kısımlar kesilir, dosyan değişmez. Tekerlekle yakınlaştır, Shift+tekerlekle kaydır, çift tıklayınca şarkının tamamını gör."));
            if (track != null) ShowHeader();
            ShowCuts();
        }

        /// <summary>Shows a track; decodes it in the background the first time.</summary>
        public void Open(TrackInfo t, int trackNumber)
        {
            TrimCache.Stop();
            track = t;
            number = trackNumber;
            shape = null;
            fadeBox.Checked = t.FadeOut;
            wave.FadeOut = t.FadeOut;
            wave.SetWave(null, 0, 0);
            ShowHeader();
            SetReady(false);
            result.Text = L.S("Getting the track ready…", "Şarkı hazırlanıyor…");
            TrackInfo opened = t;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Waveform w = TrimCache.Analyze(opened);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (track != opened) return; // another track was opened meanwhile
                        shape = w;
                        if (w == null) { result.Text = L.S("This track couldn't be read.", "Bu şarkı okunamadı."); return; }
                        wave.SetWave(w, Math.Min(opened.TrimStart, w.Frames), Math.Min(opened.TrimEnd, w.Frames));
                        SetReady(true);
                        ShowCuts();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        void ShowHeader()
        {
            subtitle.Text = number + " · " + track.Title + " · " + L.S("full length ", "asıl süre ") + Trim.Format(track.CdSamples).Split('.')[0];
            ShowRange();
        }

        // The times under the waveform: the whole track, or the zoomed stretch with tenths of a second.
        void ShowRange()
        {
            if (shape == null)
            {
                zero.Text = "0:00";
                full.Text = track != null ? Trim.Format(track.CdSamples).Split('.')[0] : "";
                return;
            }
            bool zoomed = wave.Zoomed;
            zero.Text = zoomed ? Trim.Format(wave.ViewStart) : "0:00";
            full.Text = zoomed ? Trim.Format(wave.ViewEnd) : Trim.Format(shape.Frames).Split('.')[0];
        }

        void SetReady(bool ready)
        {
            foreach (Control c in new Control[] { wave, startField, endField, playStart, playEnd, findSilence, reset, fadeBox, apply }) c.Enabled = ready;
        }

        void ShowCuts()
        {
            if (shape == null || track == null) return;
            updating = true;
            startField.Box.Text = Trim.Format(wave.CutStart);
            endField.Box.Text = Trim.Format(shape.Frames - wave.CutEnd);
            updating = false;
            long kept = shape.Frames - wave.CutStart - wave.CutEnd;
            long saved = shape.Frames - kept;
            result.Text = L.S("New length ", "Yeni süre ") + Trim.Format(kept) +
                          (saved >= 4410 ? "  ·  " + string.Format(L.S("{0} s saved", "{0} sn kazanıldı"), Math.Round(saved / 44100.0, 1)) : "");
            result.ForeColor = saved >= 4410 ? theme.Success : theme.Text;
        }

        void ReadFields()
        {
            if (updating || shape == null) return;
            long s, e;
            bool okStart = Trim.TryParse(startField.Box.Text, out s);
            bool okEnd = Trim.TryParse(endField.Box.Text, out e);
            if (!okStart) s = wave.CutStart;
            long endCut = okEnd ? shape.Frames - e : wave.CutEnd;
            wave.SetCuts(s, endCut);
            ShowCuts();
        }

        void Apply()
        {
            if (shape == null || track == null) return;
            ReadFields();
            track.TrimStart = wave.CutStart;
            track.TrimEnd = wave.CutEnd;
            track.FadeOut = fadeBox.Checked;
            // the probe may have estimated the length; the decoded file is exact
            if (track.SampleRate == 44100) track.Samples = shape.Frames;
            TrimCache.Stop();
            if (Applied != null) Applied(this, EventArgs.Empty);
        }
    }
}
