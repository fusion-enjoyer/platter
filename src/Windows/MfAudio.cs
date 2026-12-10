using System;
using System.Runtime.InteropServices;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>
    /// Reads compressed audio (MP3, AAC/M4A, ALAC, WMA, and OGG/Opus when Windows has the extension) with
    /// Windows' own Media Foundation, and tags with the Windows property system. Nothing extra to install.
    /// </summary>
    public static class MfAudio
    {
        public static readonly string[] Extensions = { ".mp3", ".m4a", ".aac", ".mp4", ".wma", ".ogg", ".oga", ".opus" };

        /// <summary>Plugs Media Foundation into Core's codec hooks. Safe to call more than once.</summary>
        public static void Register()
        {
            Codecs.Extensions = Extensions;
            Codecs.Probe = Probe;
            Codecs.Decode = Decode;
        }

        // ---------------- probing ----------------

        public static bool Probe(string path, TrackInfo track)
        {
            if (!Start()) return false;
            IMFSourceReader reader = null;
            IMFMediaType native = null;
            try
            {
                if (MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader) < 0 || reader == null) return false;
                if (reader.GetNativeMediaType(FirstAudioStream, 0, out native) < 0 || native == null) return false;
                int rate, channels;
                if (native.GetUINT32(ref MF_MT_AUDIO_SAMPLES_PER_SECOND, out rate) < 0) return false;
                if (native.GetUINT32(ref MF_MT_AUDIO_NUM_CHANNELS, out channels) < 0) return false;
                long duration = Duration(reader);
                if (duration <= 0) return false;

                track.SampleRate = rate;
                track.Channels = channels;
                track.BitsPerSample = 16;
                track.Samples = (long)Math.Round(duration / 1e7 * rate);
                ReadTags(path, track);
                return track.Samples > 0;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            finally
            {
                Release(native);
                Release(reader);
            }
        }

        static long Duration(IMFSourceReader reader)
        {
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                if (reader.GetPresentationAttribute(MediaSourceStream, ref MF_PD_DURATION, pv) < 0) return 0;
                short vt = Marshal.ReadInt16(pv);
                return vt == 21 /* VT_UI8 */ || vt == 20 /* VT_I8 */ ? Marshal.ReadInt64(pv, 8) : 0;
            }
            finally
            {
                PropVariantClear(pv);
                Marshal.FreeCoTaskMem(pv);
            }
        }

        // ---------------- decoding ----------------

        public static bool Decode(string path, IPcmSink sink)
        {
            if (!Start()) return false;
            IMFSourceReader reader = null;
            IMFMediaType wanted = null, current = null, native = null;
            try
            {
                if (MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader) < 0 || reader == null) return false;
                reader.SetStreamSelection(AllStreams, false);
                reader.SetStreamSelection(FirstAudioStream, true);

                // Lossless 16-bit sources (FLAC, ALAC) are asked for as 16-bit integers so they reach the disc
                // bit for bit; everything else as 32-bit float at its own rate. Core does the rest.
                int nativeBits = 0;
                if (reader.GetNativeMediaType(FirstAudioStream, 0, out native) >= 0 && native != null)
                    native.GetUINT32(ref MF_MT_AUDIO_BITS_PER_SAMPLE, out nativeBits);
                bool integer16 = nativeBits == 16 && IsLossless(path);

                if (MFCreateMediaType(out wanted) < 0) return false;
                wanted.SetGUID(ref MF_MT_MAJOR_TYPE, ref MFMediaType_Audio);
                if (integer16)
                {
                    wanted.SetGUID(ref MF_MT_SUBTYPE, ref MFAudioFormat_PCM);
                    wanted.SetUINT32(ref MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                }
                else wanted.SetGUID(ref MF_MT_SUBTYPE, ref MFAudioFormat_Float);
                if (reader.SetCurrentMediaType(FirstAudioStream, IntPtr.Zero, wanted) < 0) return false;
                if (reader.GetCurrentMediaType(FirstAudioStream, out current) < 0) return false;

                int rate, channels, bits;
                current.GetUINT32(ref MF_MT_AUDIO_SAMPLES_PER_SECOND, out rate);
                current.GetUINT32(ref MF_MT_AUDIO_NUM_CHANNELS, out channels);
                current.GetUINT32(ref MF_MT_AUDIO_BITS_PER_SAMPLE, out bits);
                if (rate <= 0 || channels <= 0 || bits != (integer16 ? 16 : 32)) return false;
                sink.Begin(rate, channels, integer16);

                float[] samples = new float[0];
                short[] ints = new short[0];
                while (true)
                {
                    int actual, flags;
                    long time;
                    IMFSample sample;
                    if (reader.ReadSample(FirstAudioStream, 0, out actual, out flags, out time, out sample) < 0) return false;
                    if (sample != null)
                    {
                        IMFMediaBuffer buffer = null;
                        try
                        {
                            if (sample.ConvertToContiguousBuffer(out buffer) >= 0 && buffer != null)
                            {
                                IntPtr data;
                                int max, length;
                                if (buffer.Lock(out data, out max, out length) >= 0)
                                {
                                    int count = length / (integer16 ? 2 : 4);
                                    if (samples.Length < count) samples = new float[count];
                                    if (integer16)
                                    {
                                        if (ints.Length < count) ints = new short[count];
                                        Marshal.Copy(data, ints, 0, count);
                                        for (int i = 0; i < count; i++) samples[i] = ints[i] / 32768f; // exact; CdConverter turns it back
                                    }
                                    else Marshal.Copy(data, samples, 0, count);
                                    buffer.Unlock();
                                    sink.Write(samples, count / channels);
                                }
                            }
                        }
                        finally
                        {
                            Release(buffer);
                            Release(sample);
                        }
                    }
                    if ((flags & EndOfStream) != 0) break;
                }
                return true;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            finally
            {
                Release(native);
                Release(current);
                Release(wanted);
                Release(reader);
            }
        }

        // FLAC is always lossless; .m4a may hold ALAC (lossless) or AAC, and MF reports AAC without a bit depth.
        static bool IsLossless(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ext == ".flac" || ext == ".m4a" || ext == ".wav" || ext == ".aiff" || ext == ".aif";
        }

        // ---------------- tags through the Windows property system ----------------

        static readonly Guid SummaryFormat = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9");
        static readonly Guid MusicFormat = new Guid("56A3372E-CE9C-11D2-9F0E-006097C686F6");

        static void ReadTags(string path, TrackInfo track)
        {
            IPropertyStore store = null;
            try
            {
                Guid iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref iid, out store) < 0 || store == null) return;
                track.Title = Text(store, SummaryFormat, 2);        // System.Title
                track.Artist = Text(store, MusicFormat, 2);         // System.Music.Artist
                track.AlbumTag = Text(store, MusicFormat, 4);       // System.Music.AlbumTitle
                track.AlbumArtistTag = Text(store, MusicFormat, 13); // System.Music.AlbumArtist
            }
            catch (COMException) { }
            catch (InvalidCastException) { }
            finally
            {
                Release(store);
            }
        }

        static string Text(IPropertyStore store, Guid format, int id)
        {
            PROPERTYKEY key = new PROPERTYKEY();
            key.fmtid = format;
            key.pid = id;
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                if (store.GetValue(ref key, pv) < 0) return "";
                short vt = Marshal.ReadInt16(pv);
                if (vt == 31) // VT_LPWSTR
                    return Marshal.PtrToStringUni(Marshal.ReadIntPtr(pv, 8)) ?? "";
                if (vt == (0x1000 | 31)) // VT_VECTOR | VT_LPWSTR: several artists
                {
                    int count = Marshal.ReadInt32(pv, 8);
                    IntPtr items = Marshal.ReadIntPtr(pv, 8 + IntPtr.Size);
                    string[] parts = new string[count];
                    for (int i = 0; i < count; i++) parts[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(items, i * IntPtr.Size));
                    return string.Join("; ", parts);
                }
                return "";
            }
            finally
            {
                PropVariantClear(pv);
                Marshal.FreeCoTaskMem(pv);
            }
        }

        // ---------------- plumbing ----------------

        static readonly object startLock = new object();
        static int started; // 0 = not tried, 1 = running, -1 = unavailable

        /// <summary>True when Media Foundation is available (it may be missing on Windows N editions or servers).</summary>
        public static bool Start()
        {
            lock (startLock)
            {
                if (started == 0) started = MFStartup(0x00020070, 0) >= 0 ? 1 : -1;
                return started == 1;
            }
        }

        static void Release(object com)
        {
            if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
        }

        const int FirstAudioStream = unchecked((int)0xFFFFFFFD);
        const int AllStreams = unchecked((int)0xFFFFFFFE);
        const int MediaSourceStream = unchecked((int)0xFFFFFFFF);
        const int EndOfStream = 0x2;

        static Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        static Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid MFMediaType_Audio = new Guid("73647561-0000-0010-8000-00AA00389B71");
        static Guid MFAudioFormat_Float = new Guid("00000003-0000-0010-8000-00AA00389B71");
        static Guid MFAudioFormat_PCM = new Guid("00000001-0000-0010-8000-00AA00389B71");
        static Guid MF_MT_AUDIO_NUM_CHANNELS = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        static Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        static Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
        static Guid MF_PD_DURATION = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a");

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType type);
        [DllImport("mfreadwrite.dll")] static extern int MFCreateSourceReaderFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr attributes, out IMFSourceReader reader);
        [DllImport("ole32.dll")] static extern int PropVariantClear(IntPtr pv);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr bindContext, int flags, ref Guid iid, out IPropertyStore store);

        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY
        {
            public Guid fmtid;
            public int pid;
        }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, IntPtr value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, IntPtr value);
            [PreserveSig] int Commit();
        }

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection(int stream, [MarshalAs(UnmanagedType.Bool)] out bool selected);
            [PreserveSig] int SetStreamSelection(int stream, [MarshalAs(UnmanagedType.Bool)] bool selected);
            [PreserveSig] int GetNativeMediaType(int stream, int index, out IMFMediaType type);
            [PreserveSig] int GetCurrentMediaType(int stream, out IMFMediaType type);
            [PreserveSig] int SetCurrentMediaType(int stream, IntPtr reserved, IMFMediaType type);
            [PreserveSig] int SetCurrentPosition(ref Guid format, IntPtr position);
            [PreserveSig] int ReadSample(int stream, int control, out int actualStream, out int flags, out long timestamp, out IMFSample sample);
            [PreserveSig] int Flush(int stream);
            [PreserveSig] int GetServiceForStream(int stream, ref Guid service, ref Guid riid, out IntPtr obj);
            [PreserveSig] int GetPresentationAttribute(int stream, ref Guid attribute, IntPtr value);
        }

        // IMFAttributes methods come first in every IMF* interface below; unused ones are placeholders that keep the vtable order.
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaType
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare();
            [PreserveSig] int GetUINT32(ref Guid key, out int value);
            void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
            [PreserveSig] int SetUINT32(ref Guid key, int value);
            void SetUINT64(); void SetDouble();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
            void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
            void GetMajorType(); void IsCompressedFormat(); void IsEqual(); void GetRepresentation(); void FreeRepresentation();
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID();
            void GetStringLength(); void GetString(); void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID(); void SetString();
            void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
            void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime(); void SetSampleTime(); void GetSampleDuration(); void SetSampleDuration();
            void GetBufferCount(); void GetBufferByIndex();
            [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
            void AddBuffer(); void RemoveBufferByIndex(); void RemoveAllBuffers(); void GetTotalLength(); void CopyToBuffer();
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr data, out int maxLength, out int currentLength);
            [PreserveSig] int Unlock();
            [PreserveSig] int GetCurrentLength(out int length);
            [PreserveSig] int SetCurrentLength(int length);
            [PreserveSig] int GetMaxLength(out int length);
        }
    }
}
