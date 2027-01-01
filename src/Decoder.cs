using System;
using System.IO;
using System.Runtime.InteropServices;

// Synchronous Media Foundation reader. Create, use and dispose on the producer
// thread. No COM calls, file I/O or resampling run on the audio callback.
internal sealed class Decoder : IDisposable
{
    const int All = -2, Audio = -3, Source = -1;
    readonly int rate;
    readonly bool isFlac;
    long discard;
    public Func<bool> CancelSeek { private get; set; }
    bool started, finished;
    Reader reader;
    float[] packet = new float[8192];
    int offset, available;
    long seekTime = -1;
    public double Duration { get; private set; }

    public Decoder(string path, int rate)
    {
        if (rate < 8000 || rate > 384000) throw new ArgumentOutOfRangeException("rate");
        this.rate = rate;
        path = Path.GetFullPath(path);
        isFlac = string.Equals(Path.GetExtension(path), ".flac", StringComparison.OrdinalIgnoreCase);
        if (path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path))
            throw new FileNotFoundException("Select an existing local audio file.", path);
        Check(MFStartup(0x20070, 1)); // MFSTARTUP_NOSOCKET
        started = true;
        try
        {
            Check(MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader));
            Check(reader.SetStreamSelection(All, 0));
            Check(reader.SetStreamSelection(Audio, 1));
            Wave w = new Wave { tag = 3, channels = 2, rate = rate, bytesPerSecond = rate * 8, alignment = 8, bits = 32 };
            IntPtr type;
            Check(MFCreateMediaType(out type));
            try
            {
                Check(MFInitMediaTypeFromWaveFormatEx(type, ref w, Marshal.SizeOf(typeof(Wave))));
                Check(reader.SetCurrentMediaType(Audio, IntPtr.Zero, type));
            }
            finally { Marshal.Release(type); }
            CheckFormat();
            Guid key = new Guid("6C990D33-BB8E-477A-8598-0D5D96FCD88A");
            Prop duration;
            if (reader.GetPresentationAttribute(Source, ref key, out duration) >= 0)
            {
                if (duration.vt == 21 || duration.vt == 20)
                    Duration = Math.Max(0, duration.ticks * 1e-7);
                PropVariantClear(ref duration);
            }
        }
        catch { Dispose(); throw; }
    }

    void CheckFormat()
    {
        IntPtr type;
        Check(reader.GetCurrentMediaType(Audio, out type));
        try
        {
            IntPtr ptr;
            int size;
            Check(MFCreateWaveFormatExFromMFMediaType(type, out ptr, out size, 0));
            try
            {
                Wave w = (Wave)Marshal.PtrToStructure(ptr, typeof(Wave));
                int codec = w.tag == 0xFFFE && size >= 40 ? Marshal.ReadInt32(ptr, 24) : w.tag;
                if (codec != 3 || w.channels != 2 || w.rate != rate || w.bits != 32 || w.alignment != 8)
                    throw new NotSupportedException("Cannot decode stereo float at " + rate + " Hz.");
            }
            finally { Marshal.FreeCoTaskMem(ptr); }
        }
        finally { Marshal.Release(type); }
    }

    public void Seek(double seconds)
    {
        if (reader == null) throw new ObjectDisposedException("Decoder");
        if (double.IsNaN(seconds) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException("seconds");
        if (Duration > 0) seconds = Math.Min(seconds, Duration);
        // MF's native FLAC source can estimate nonzero seeks from byte offsets,
        // returning inaccurate timestamps as well as audio. Use a known origin
        // and count output frames on the producer. Cost scales with position.
        long toSkip = isFlac ? checked((long)Math.Round(Math.Max(0, seconds) * rate)) : 0;
        Prop pos = new Prop { vt = 20, ticks = isFlac ? 0 : checked((long)Math.Round(Math.Max(0, seconds) * 1e7)) };
        Guid time = Guid.Empty;
        Check(reader.SetCurrentPosition(ref time, ref pos));
        seekTime = pos.ticks;
        discard = toSkip;
        offset = available = 0;
        finished = false;
    }

    public int Read(float[] dst, int frames)
    {
        if (reader == null) throw new ObjectDisposedException("Decoder");
        if (frames < 0 || frames > dst.Length / 2) throw new ArgumentOutOfRangeException("frames");
        int done = 0;
        while (done < frames)
        {
            if (available == 0)
            {
                if (finished) break;
                NextPacket();
                continue;
            }
            if (discard > 0)
            {
                if (CancelSeek != null && CancelSeek()) return 0;
                int skip = (int)Math.Min(discard, available);
                offset += skip;
                available -= skip;
                discard -= skip;
                continue;
            }
            int take = Math.Min(available, frames - done);
            Array.Copy(packet, 2 * offset, dst, 2 * done, 2 * take);
            done += take;
            offset += take;
            available -= take;
        }
        return done;
    }

    void NextPacket()
    {
        int stream, flags;
        long time;
        Sample s;
        Check(reader.ReadSample(Audio, 0, out stream, out flags, out time, out s));
        try
        {
            if ((flags & 1) != 0) throw new IOException("Audio decode failed.");
            if ((flags & 0x20) != 0) CheckFormat();
            finished = (flags & 2) != 0;
            if (s == null) return;
            MediaBuffer buf;
            Check(s.ConvertToContiguousBuffer(out buf));
            try
            {
                IntPtr ptr;
                int capacity, bytes;
                Check(buf.Lock(out ptr, out capacity, out bytes));
                try
                {
                    if ((bytes & 7) != 0 || bytes < 0 || bytes > capacity) throw new InvalidDataException("Invalid audio packet.");
                    if (packet.Length < bytes / 4) packet = new float[bytes / 4];
                    Marshal.Copy(ptr, packet, 0, bytes / 4);
                    offset = 0;
                    available = bytes / 8;
                    if (seekTime >= 0)
                    {
                        // A seek can land on an earlier compressed packet boundary.
                        offset = (int)Math.Min(available, Math.Round(Math.Max(0, seekTime - time) * 1e-7 * rate));
                        available -= offset;
                        if (available > 0) seekTime = -1;
                    }
                }
                finally { Check(buf.Unlock()); }
            }
            finally { Marshal.ReleaseComObject(buf); }
        }
        finally { if (s != null) Marshal.ReleaseComObject(s); }
    }

    public void Dispose()
    {
        if (reader != null) { Marshal.ReleaseComObject(reader); reader = null; }
        if (started) { MFShutdown(); started = false; }
    }

    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Wave
    {
        public ushort tag, channels;
        public int rate, bytesPerSecond;
        public ushort alignment, bits, extra;
    }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Prop
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public long ticks;
    }

    [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr type);
    [DllImport("mfplat.dll")] static extern int MFInitMediaTypeFromWaveFormatEx(IntPtr type, ref Wave wave, int size);
    [DllImport("mfplat.dll")] static extern int MFCreateWaveFormatExFromMFMediaType(IntPtr type, out IntPtr wave, out int size, int flags);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int MFCreateSourceReaderFromURL(string path, IntPtr attrs, out Reader reader);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Prop p);

    [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Reader
    {
        void GetStreamSelection();
        [PreserveSig] int SetStreamSelection(int stream, int selected);
        void GetNativeMediaType();
        [PreserveSig] int GetCurrentMediaType(int stream, out IntPtr type);
        [PreserveSig] int SetCurrentMediaType(int stream, IntPtr reserved, IntPtr type);
        [PreserveSig] int SetCurrentPosition(ref Guid format, ref Prop position);
        [PreserveSig] int ReadSample(int stream, int control, out int actual, out int flags, out long time, out Sample sample);
        void Flush();
        void GetServiceForStream();
        [PreserveSig] int GetPresentationAttribute(int stream, ref Guid key, out Prop prop);
    }
    [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Sample
    {
        // Inherited IMFAttributes methods occupy slots 3 to 32.
        void Gap03(); void Gap04(); void Gap05(); void Gap06(); void Gap07();
        void Gap08(); void Gap09(); void Gap10(); void Gap11(); void Gap12();
        void Gap13(); void Gap14(); void Gap15(); void Gap16(); void Gap17();
        void Gap18(); void Gap19(); void Gap20(); void Gap21(); void Gap22();
        void Gap23(); void Gap24(); void Gap25(); void Gap26(); void Gap27();
        void Gap28(); void Gap29(); void Gap30(); void Gap31(); void Gap32();
        void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime(); void SetSampleTime();
        void GetSampleDuration(); void SetSampleDuration(); void GetBufferCount(); void GetBufferByIndex();
        [PreserveSig] int ConvertToContiguousBuffer(out MediaBuffer buffer);
    }
    [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr ptr, out int capacity, out int length);
        [PreserveSig] int Unlock();
    }
}
