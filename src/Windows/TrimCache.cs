using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Text;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// Decoded CD-format copies of tracks that were opened in the trim panel (or checked for silence), kept in a temp
    /// folder for the session so the waveform, listening and the burn don't decode them again.
    /// </summary>
    public static class TrimCache
    {
        static readonly object gate = new object();
        static readonly Dictionary<string, string> wavs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Waveform> shapes = new Dictionary<string, Waveform>(StringComparer.OrdinalIgnoreCase);
        static string folder;
        static SoundPlayer player;

        static string Folder
        {
            get
            {
                if (folder == null)
                {
                    folder = Path.Combine(Path.GetTempPath(), "platter-cache-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(folder);
                }
                return folder;
            }
        }

        /// <summary>The cached CD WAV for a track, or null.</summary>
        public static string Lookup(TrackInfo track)
        {
            lock (gate)
            {
                string path;
                return wavs.TryGetValue(track.Path, out path) && File.Exists(path) ? path : null;
            }
        }

        /// <summary>Decodes the track (once) and measures it. Call from a worker thread; null if it can't be decoded.</summary>
        public static Waveform Analyze(TrackInfo track)
        {
            lock (gate)
            {
                Waveform known;
                if (shapes.TryGetValue(track.Path, out known) && Lookup(track) != null) return known;
            }
            string wav = Path.Combine(Folder, Guid.NewGuid().ToString("N").Substring(0, 12) + ".wav");
            if (!Burner.ToCdWav(track, wav, Folder, new StringBuilder())) return null;
            Waveform w = Waveform.FromCdWav(wav);
            lock (gate)
            {
                wavs[track.Path] = wav;
                shapes[track.Path] = w;
            }
            return w;
        }

        /// <summary>Plays a stretch of the decoded track: from <paramref name="from"/> for <paramref name="length"/> CD samples.</summary>
        public static void Play(TrackInfo track, long from, long length, bool fadeAtEnd)
        {
            string wav = Lookup(track);
            if (wav == null) return;
            Stop();
            byte[] data;
            using (FileStream input = new FileStream(wav, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long frames = Math.Max(0, (input.Length - 44) / 4);
                from = Math.Max(0, Math.Min(frames, from));
                length = Math.Max(0, Math.Min(frames - from, length));
                data = new byte[length * 4];
                input.Position = 44 + from * 4;
                int got = 0;
                while (got < data.Length)
                {
                    int n = input.Read(data, got, data.Length - got);
                    if (n <= 0) break;
                    got += n;
                }
            }
            if (fadeAtEnd)
            {
                long frames = data.Length / 4, fade = Math.Min(frames, Trim.FadeSeconds * 44100L);
                for (long f = frames - fade; f < frames; f++)
                {
                    double gain = 1.0 - (double)(f - (frames - fade) + 1) / fade;
                    for (int c = 0; c < 2; c++)
                    {
                        long i = f * 4 + c * 2;
                        short v = (short)(data[i] | (data[i + 1] << 8));
                        short g = (short)Math.Round(v * gain);
                        data[i] = (byte)g;
                        data[i + 1] = (byte)(g >> 8);
                    }
                }
            }
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(44100); w.Write(44100 * 4); w.Write((short)4); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
            w.Flush();
            ms.Position = 0;
            player = new SoundPlayer(ms);
            player.Play();
        }

        public static void Stop()
        {
            if (player != null) { player.Stop(); player.Dispose(); player = null; }
        }

        /// <summary>Deletes the temp folder; called when the window closes.</summary>
        public static void Clear()
        {
            Stop();
            lock (gate)
            {
                wavs.Clear();
                shapes.Clear();
                if (folder != null) { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
                folder = null;
            }
        }
    }
}
