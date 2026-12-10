using System;

namespace Platter.Core
{
    /// <summary>Receives decoded audio as 32-bit float samples, interleaved by channel.</summary>
    public interface IPcmSink
    {
        /// <summary>Called once before any audio. <paramref name="exact16"/> means the samples are 16-bit integers turned into floats, so they can be written back without dithering.</summary>
        void Begin(int sampleRate, int channels, bool exact16);
        void Write(float[] samples, int frames);
    }

    /// <summary>
    /// Formats Platter can't read by itself (MP3, M4A, ...). The platform front end plugs in a prober and a decoder:
    /// Media Foundation on Windows, something like ffmpeg on Linux. Core stays free of platform code.
    /// </summary>
    public static class Codecs
    {
        /// <summary>Extra file extensions (lower case, with the dot) the plugged-in decoder handles.</summary>
        public static string[] Extensions = new string[0];

        /// <summary>Fills rate, channels, length and, when it can, title/artist/album of a file. Returns false if it can't read it.</summary>
        public static Func<string, TrackInfo, bool> Probe;

        /// <summary>Decodes a whole file into the sink. Returns false on failure.</summary>
        public static Func<string, IPcmSink, bool> Decode;

        public static bool Handles(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return Probe != null && Decode != null && Array.IndexOf(Extensions, ext) >= 0;
        }
    }
}
