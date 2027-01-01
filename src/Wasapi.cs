using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// One owner thread constructs, renders and disposes a stream. Devices() may run on the GUI thread.
internal sealed class Wasapi : IDisposable
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Enumerator {}

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnum
    {
        void Enumerate(int flow, int state, out IDevices devices);
        void Default(int flow, int role, out IDevice device);
        void FromId([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void Count(out int count);
        void Item(int index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid guid, int context, IntPtr args, out IClient client);
        void Properties(int mode, out IStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential, Pack=4)]
    private struct Key { public Guid format; public int index; }

    [StructLayout(LayoutKind.Explicit, Size=24)]
    private struct Variant {
        [FieldOffset(0)] public short type;
        [FieldOffset(8)] public IntPtr str;
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStore
    {
        void Count(out int count);
        void KeyAt(int index, out Key key);
        void Value(ref Key key, out Variant value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClient
    {
        void Initialize(int mode, int flags, long duration, long periodicity, IntPtr mix, IntPtr session);
        void GetBufferSize(out int frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
        void GetMixFormat(out IntPtr mix);
        void GetDevicePeriod(out long normal, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr handle);
        void GetService(ref Guid guid, out IRender render);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IRender
    {
        void GetBuffer(int frames, out IntPtr data);
        void ReleaseBuffer(int frames, int flags);
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref Variant value);
    [DllImport("avrt.dll", CharSet=CharSet.Unicode)]
    private static extern IntPtr AvSetMmThreadCharacteristics(string task, ref uint index);
    [DllImport("avrt.dll")] private static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);

    private static void Release(object o) { if (o != null) Marshal.ReleaseComObject(o); }

    private static string Friendly(IDevice d)
    {
        IStore props = null;
        Variant v = new Variant();
        try
        {
            d.Properties(0, out props);
            Key key = new Key { format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), index=14 };
            props.Value(ref key, out v);
            if (v.type == 31 && v.str != IntPtr.Zero) return Marshal.PtrToStringUni(v.str);
        }
        catch (COMException) {}
        finally { PropVariantClear(ref v); Release(props); }
        string id;
        d.GetId(out id);
        return id;
    }

    // Preserve the endpoint ID selected by the user across device order changes and hot-unplug.
    private static volatile string[] ids;
    internal static string DeviceId(int i){return ids[i];}
    public static string[] Devices()
    {
        IEnum selector = (IEnum)new Enumerator();
        IDevices devices = null;
        List<string> names = new List<string> { "Windows 默认输出" };
        List<string> keys = new List<string> { null };
        try
        {
            selector.Enumerate(0, 1, out devices);
            int n;
            devices.Count(out n);
            for (int i=0; i<n; ++i)
            {
                IDevice device = null;
                try
                {
                    devices.Item(i, out device);
                    string id;
                    device.GetId(out id);
                    names.Add(Friendly(device));
                    keys.Add(id);
                }
                catch (COMException) {} // disappeared during enumeration
                finally { Release(device); }
            }
            ids = keys.ToArray();
            return names.ToArray();
        }
        finally { Release(devices); Release(selector); }
    }

    public int Rate, BufferFrames, Padding, Capacity;
    public double LatencyMs, PeriodMs, MaxGapMs;
    public long Underruns, FramesWritten, Calls;
    public bool Mmcss;
    public string Name;
    private IClient client;
    private IRender sink;
    private AutoResetEvent ready;
    private float[] data;

    public Wasapi(int deviceIndex,bool steady=false)
    {
        IEnum selector = (IEnum)new Enumerator();
        IDevice device = null;
        IntPtr fmt = IntPtr.Zero;
        try
        {
            if (deviceIndex == 0) selector.Default(0, 1, out device);
            else
            {
                if (ids == null) Devices();
                string[] snapshot = ids;
                if (deviceIndex < 0 || deviceIndex >= snapshot.Length)
                    throw new ArgumentOutOfRangeException("deviceIndex");
                selector.FromId(snapshot[deviceIndex], out device);
            }
            Name = Friendly(device);
            Guid iid = typeof(IClient).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out client);
            client.GetMixFormat(out fmt);
            int tag = (ushort)Marshal.ReadInt16(fmt);
            int channels = Marshal.ReadInt16(fmt,2);
            Rate = Marshal.ReadInt32(fmt,4);
            int align = Marshal.ReadInt16(fmt,12);
            int bits = Marshal.ReadInt16(fmt,14);
            if (tag == 0xfffe && Marshal.ReadInt16(fmt,16) >= 22 &&
                (Guid)Marshal.PtrToStructure(IntPtr.Add(fmt,24), typeof(Guid)) ==
                     new Guid("00000003-0000-0010-8000-00aa00389b71")) tag = 3;
            if (channels != 2 || align != 8 || bits != 32 || tag != 3 || Rate < 32000 || Rate > 192000)
                throw new NotSupportedException("请选择双声道耳机输出（32–192 kHz，Windows 混音格式需为 32 位浮点）。");
            long normal, min, latency;
            client.GetDevicePeriod(out normal, out min);
            PeriodMs = normal / 10000.0;
            // Two periods for fast switching. Optional scheduling margin on busy PCs.
            int periods=steady?4:2;
            client.Initialize(0, 0x40000, normal*periods, 0, fmt, IntPtr.Zero);
            client.GetBufferSize(out Capacity);
            BufferFrames=Math.Min(Capacity,(int)Math.Round(Rate*PeriodMs*periods/1000.0));
            client.GetStreamLatency(out latency);
            LatencyMs = latency / 10000.0;
            ready = new AutoResetEvent(false);
            client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
            iid = typeof(IRender).GUID;
            client.GetService(ref iid, out sink);
            data = new float[checked(BufferFrames * 2)];
        }
        catch { Dispose(); throw; }
        finally
        {
            Marshal.FreeCoTaskMem(fmt);
            Release(device);
            Release(selector);
        }
    }

    private void Commit(int n)
    {
        IntPtr ptr;
        sink.GetBuffer(n, out ptr);
        Marshal.Copy(data, 0, ptr, n*2);
        sink.ReleaseBuffer(n, 0);
        FramesWritten += n;
        ++Calls;
    }

    // Supply exactly n frames on true. On false discard the scratch block and drain previous writes.
    public void Run(Func<float[],int,bool> render)
    {
        if (client == null) throw new ObjectDisposedException("Wasapi");
        if (Calls != 0) throw new InvalidOperationException("每个输出流只能启动一次。");
        if (!render(data, BufferFrames)) return;
        Commit(BufferFrames);
        uint taskIndex = 0;
        IntPtr task = AvSetMmThreadCharacteristics("Pro Audio", ref taskIndex);
        Mmcss = task != IntPtr.Zero;
        bool started = false;
        try
        {
            client.Start();
            started = true;
            long last = Stopwatch.GetTimestamp();
            double scale = 1000.0 / Stopwatch.Frequency;
            while (true)
            {
                if (!ready.WaitOne(1500)) throw new TimeoutException("耳机输出设备未响应，请检查连接或重新选择设备。");
                client.GetCurrentPadding(out Padding);
                int n = BufferFrames - Padding;
                if (n <= 0) continue;
                long now = Stopwatch.GetTimestamp();
                MaxGapMs = Math.Max(MaxGapMs, (now-last)*scale);
                last = now;
                // A zero queue observation indicates risk, not proof of an audible dropout.
                if (Padding == 0) ++Underruns;
                if (!render(data,n))
                {
                    for (int i=0; Padding > 0 && i<64; ++i)
                    {
                        if (!ready.WaitOne(250)) break;
                        client.GetCurrentPadding(out Padding);
                    }
                    return;
                }
                Commit(n);
            }
        }
        finally
        {
            try { if (started) client.Stop(); }
            finally { if (Mmcss) AvRevertMmThreadCharacteristics(task); }
        }
    }

    public void Dispose()
    {
        Release(sink); sink = null;
        Release(client); client = null;
        if (ready != null) { ready.Dispose(); ready = null; }
    }
}
