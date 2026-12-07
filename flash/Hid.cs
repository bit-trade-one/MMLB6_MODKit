// Minimal HID access for MMLB6_Flash (SetupDi enumeration + overlapped ReadFile/WriteFile).
// C# 5 only (built with the Windows built-in csc). ASCII only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MMLB6_Flash
{
    class HidDeviceInfo
    {
        public string Path;
        public ushort Vid;
        public ushort Pid;
    }

    class HidDevice : IDisposable
    {
        SafeFileHandle handle;
        FileStream stream;
        public int InputLength;    // report length including the report ID byte (65 for a 64-byte report)
        public int OutputLength;

        // ---- enumeration ----
        public static List<HidDeviceInfo> Enumerate(ushort vid, ushort pid)
        {
            List<HidDeviceInfo> list = new List<HidDeviceInfo>();
            Guid hidGuid;
            Native.HidD_GetHidGuid(out hidGuid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
            try
            {
                for (uint i = 0; ; i++)
                {
                    Native.SP_DEVICE_INTERFACE_DATA ifData = new Native.SP_DEVICE_INTERFACE_DATA();
                    ifData.cbSize = (uint)Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA));
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref ifData)) break;
                    uint required;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required == 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal((int)required);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 on 64-bit, 6 on 32-bit
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref ifData, buf, required, out required, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                        HidDeviceInfo info = QueryIds(path);
                        if (info != null && info.Vid == vid && info.Pid == pid) list.Add(info);
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        static HidDeviceInfo QueryIds(string path)
        {
            // access 0: attributes can be read even if another process has the device open
            using (SafeFileHandle h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null;
                Native.HIDD_ATTRIBUTES a = new Native.HIDD_ATTRIBUTES();
                a.Size = Marshal.SizeOf(typeof(Native.HIDD_ATTRIBUTES));
                if (!Native.HidD_GetAttributes(h, ref a)) return null;
                HidDeviceInfo info = new HidDeviceInfo();
                info.Path = path; info.Vid = a.VendorID; info.Pid = a.ProductID;
                return info;
            }
        }

        // ---- open / close ----
        public static HidDevice Open(string path)
        {
            SafeFileHandle h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                                                 IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) throw new IOException("cannot open HID device (error " + Marshal.GetLastWin32Error() + ")");
            HidDevice d = new HidDevice();
            d.handle = h;
            IntPtr pp;
            if (Native.HidD_GetPreparsedData(h, out pp))
            {
                Native.HIDP_CAPS caps;
                if (Native.HidP_GetCaps(pp, out caps) == Native.HIDP_STATUS_SUCCESS)
                {
                    d.InputLength = caps.InputReportByteLength;
                    d.OutputLength = caps.OutputReportByteLength;
                }
                Native.HidD_FreePreparsedData(pp);
            }
            if (d.InputLength == 0) d.InputLength = 65;
            if (d.OutputLength == 0) d.OutputLength = 65;
            d.stream = new FileStream(h, FileAccess.ReadWrite, 1, true);
            return d;
        }

        public void Dispose()
        {
            if (stream != null) { try { stream.Dispose(); } catch (Exception) { } stream = null; }
            if (handle != null) { handle.Dispose(); handle = null; }
        }

        // Discard input reports queued in the Windows HID driver (e.g. replies to another program)
        public void Flush()
        {
            Native.HidD_FlushQueue(handle);
        }

        // packet: the report data without the report ID (up to OutputLength-1 bytes; the rest is zero)
        public void Write(byte[] packet, int timeoutMs)
        {
            byte[] buf = new byte[OutputLength];
            Array.Copy(packet, 0, buf, 1, Math.Min(packet.Length, OutputLength - 1));
            IAsyncResult ar = stream.BeginWrite(buf, 0, buf.Length, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
            {
                Native.CancelIoEx(handle, IntPtr.Zero);
                try { stream.EndWrite(ar); } catch (Exception) { }
                throw new TimeoutException("HID write timeout");
            }
            stream.EndWrite(ar);
        }

        // returns the report data without the report ID, or null on timeout
        public byte[] Read(int timeoutMs)
        {
            byte[] buf = new byte[InputLength];
            IAsyncResult ar = stream.BeginRead(buf, 0, buf.Length, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
            {
                Native.CancelIoEx(handle, IntPtr.Zero);
                try { stream.EndRead(ar); } catch (Exception) { }
                return null;
            }
            int n = stream.EndRead(ar);
            if (n < 2) return null;
            byte[] r = new byte[n - 1];
            Array.Copy(buf, 1, r, 0, n - 1);
            return r;
        }

        // Read until a report whose first byte is cmd (other reports are skipped). null on timeout.
        public byte[] ReadReply(byte cmd, int timeoutMs)
        {
            DateTime end = DateTime.Now.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.Now).TotalMilliseconds;
                if (left <= 0) return null;
                byte[] r = Read(left);
                if (r == null) return null;
                if (r.Length > 0 && r[0] == cmd) return r;
            }
        }
    }

    static class Native
    {
        public const uint DIGCF_PRESENT = 0x02, DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int HIDP_STATUS_SUCCESS = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                          NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                          NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr pp);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
        [DllImport("hid.dll")] public static extern bool HidD_FlushQueue(SafeFileHandle h);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, uint index, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint size, out uint required, IntPtr devInfo);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);
    }
}
