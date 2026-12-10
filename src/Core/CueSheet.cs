using System;
using System.Text;

namespace Platter.Core
{
    /// <summary>Builds the cue sheet cdrecord reads: one WAV per track, gapless, with optional CD-Text.</summary>
    public static class CueSheet
    {
        /// <summary>Name of the prepared WAV for the track at a zero-based index: 01.wav, 02.wav, ...</summary>
        public static string WavName(int index)
        {
            return (index + 1).ToString("00") + ".wav";
        }

        public static string Build(Album album, bool withText)
        {
            return Build(album, withText, 0);
        }

        /// <summary>
        /// <paramref name="gapSeconds"/> adds that much silence before every track but the first (PREGAP);
        /// 0 gives gapless playback.
        /// </summary>
        public static string Build(Album album, bool withText, int gapSeconds)
        {
            StringBuilder cue = new StringBuilder();
            if (withText)
            {
                Field(cue, "", "PERFORMER", album.Artist);
                Field(cue, "", "TITLE", album.Title);
            }
            for (int i = 0; i < album.Tracks.Count; i++)
            {
                TrackInfo track = album.Tracks[i];
                cue.Append("FILE \"").Append(WavName(i)).Append("\" WAVE\n");
                cue.Append("  TRACK ").Append((i + 1).ToString("00")).Append(" AUDIO\n");
                if (withText)
                {
                    Field(cue, "    ", "TITLE", track.Title);
                    Field(cue, "    ", "PERFORMER", track.Artist.Length > 0 ? track.Artist : album.Artist);
                }
                if (gapSeconds > 0 && i > 0)
                    cue.Append("    PREGAP 00:").Append(gapSeconds.ToString("00")).Append(":00\n");
                cue.Append("    INDEX 01 00:00:00\n");
            }
            return cue.ToString();
        }

        // Empty text is left out rather than written as an empty field.
        static void Field(StringBuilder cue, string indent, string key, string value)
        {
            string clean = CdText.Clean(value);
            if (clean.Length == 0) return;
            cue.Append(indent).Append(key).Append(" \"").Append(clean).Append("\"\n");
        }
    }
}
