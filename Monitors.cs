using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Guiwei
{
    public static class Monitors
    {
        private const uint MONITORINFOF_PRIMARY = 0x00000001;
        private const uint EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;
        private const int MDT_EFFECTIVE_DPI = 0;
        private const int LOGPIXELSX = 88;

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public uint StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [DllImport("user32.dll", EntryPoint = "EnumDisplayMonitors", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("Shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        private class RawMonitor
        {
            public Display Screen;
            public RECT MonitorRect;
            public RECT WorkRect;
            public string GdiName = "";
        }

        public static List<Display> Read()
        {
            List<RawMonitor> raw = new List<RawMonitor>();
            MonitorEnumProc callback = delegate(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData)
            {
                try
                {
                    MONITORINFOEX mi = new MONITORINFOEX();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                    mi.szDevice = "";
                    if (!GetMonitorInfo(hMonitor, ref mi))
                    {
                        return true;
                    }

                    int left = mi.rcWork.Left;
                    int top = mi.rcWork.Top;
                    int right = mi.rcWork.Right;
                    int bottom = mi.rcWork.Bottom;
                    if (right - left <= 0 || bottom - top <= 0)
                    {
                        left = mi.rcMonitor.Left;
                        top = mi.rcMonitor.Top;
                        right = mi.rcMonitor.Right;
                        bottom = mi.rcMonitor.Bottom;
                    }
                    if (right - left <= 0 || bottom - top <= 0)
                    {
                        return true;
                    }

                    string gdiName = (mi.szDevice == null ? "" : mi.szDevice.Trim());
                    int dpi = GetMonitorDpi(hMonitor);
                    int stepX = Scale(75, dpi);
                    int stepY = Scale(75, dpi);
                    int iconW = Scale(48, dpi);
                    int iconH = Scale(48, dpi);
                    int marginX = (stepX - iconW) / 2;
                    int marginY = (stepY - iconH) / 2;
                    if (marginX < 0)
                    {
                        marginX = 0;
                    }
                    if (marginY < 0)
                    {
                        marginY = 0;
                    }

                    string id;
                    string name;
                    ResolveDevice(gdiName, out id, out name);

                    Display d = new Display();
                    d.Id = id;
                    d.Name = name;
                    d.Primary = (mi.dwFlags & MONITORINFOF_PRIMARY) != 0;
                    d.X = left;
                    d.Y = top;
                    d.W = right - left;
                    d.H = bottom - top;
                    d.Dpi = dpi;
                    d.StepX = stepX;
                    d.StepY = stepY;
                    d.OriginX = left + marginX;
                    d.OriginY = top + marginY;

                    RawMonitor r = new RawMonitor();
                    r.Screen = d;
                    r.MonitorRect = mi.rcMonitor;
                    r.WorkRect = mi.rcWork;
                    r.GdiName = gdiName;
                    raw.Add(r);
                }
                catch (Exception)
                {
                }
                return true;
            };

            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            }
            catch (Exception)
            {
            }
            GC.KeepAlive(callback);

            List<Display> result = new List<Display>();
            if (raw.Count == 0)
            {
                return result;
            }

            bool hasPrimary = false;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i].Screen.Primary)
                {
                    hasPrimary = true;
                    break;
                }
            }
            if (!hasPrimary)
            {
                RawMonitor pick = null;
                for (int i = 0; i < raw.Count; i++)
                {
                    if (RectContains(raw[i].WorkRect, 0, 0) || RectContains(raw[i].MonitorRect, 0, 0))
                    {
                        pick = raw[i];
                        break;
                    }
                }
                if (pick == null)
                {
                    pick = raw[0];
                }
                pick.Screen.Primary = true;
            }

            raw.Sort(delegate(RawMonitor a, RawMonitor b)
            {
                if (a.Screen.Primary != b.Screen.Primary)
                {
                    return a.Screen.Primary ? -1 : 1;
                }
                int c = a.Screen.X.CompareTo(b.Screen.X);
                if (c != 0)
                {
                    return c;
                }
                c = a.Screen.Y.CompareTo(b.Screen.Y);
                if (c != 0)
                {
                    return c;
                }
                c = string.CompareOrdinal(a.Screen.Id, b.Screen.Id);
                if (c != 0)
                {
                    return c;
                }
                return string.CompareOrdinal(a.GdiName, b.GdiName);
            });

            List<RawMonitor> kept = new List<RawMonitor>();
            Dictionary<string, int> idCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < raw.Count; i++)
            {
                RawMonitor r = raw[i];

                bool clone = false;
                for (int k = 0; k < kept.Count; k++)
                {
                    if (RectEquals(kept[k].MonitorRect, r.MonitorRect))
                    {
                        clone = true;
                        break;
                    }
                }
                if (clone)
                {
                    continue;
                }

                string baseId = (r.Screen.Id == null ? "" : r.Screen.Id.Trim());
                if (baseId.Length == 0)
                {
                    baseId = "GDI:UNNAMED";
                }
                int count;
                if (!idCounts.TryGetValue(baseId, out count))
                {
                    count = 0;
                }
                count++;
                idCounts[baseId] = count;
                if (count > 1)
                {
                    r.Screen.Id = baseId + "#" + count.ToString();
                }
                else
                {
                    r.Screen.Id = baseId;
                }

                kept.Add(r);
                result.Add(r.Screen);
            }

            return result;
        }

        private static int Scale(int value, int dpi)
        {
            if (dpi <= 0)
            {
                dpi = 96;
            }
            long scaled = ((long)value * (long)dpi + 48L) / 96L;
            if (scaled < 1L)
            {
                scaled = 1L;
            }
            if (scaled > 100000L)
            {
                scaled = 100000L;
            }
            return (int)scaled;
        }

        private static int GetMonitorDpi(IntPtr hMonitor)
        {
            try
            {
                uint dpiX;
                uint dpiY;
                int hr = GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out dpiX, out dpiY);
                if (hr == 0 && dpiX >= 48 && dpiX <= 960)
                {
                    return (int)dpiX;
                }
            }
            catch (DllNotFoundException)
            {
            }
            catch (EntryPointNotFoundException)
            {
            }
            catch (Exception)
            {
            }
            return GetFallbackDpi();
        }

        private static int GetFallbackDpi()
        {
            try
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                if (dc != IntPtr.Zero)
                {
                    int dpi = GetDeviceCaps(dc, LOGPIXELSX);
                    ReleaseDC(IntPtr.Zero, dc);
                    if (dpi >= 48 && dpi <= 960)
                    {
                        return dpi;
                    }
                }
            }
            catch (Exception)
            {
            }
            return 96;
        }

        private static void ResolveDevice(string gdiName, out string id, out string name)
        {
            id = "";
            name = "";
            try
            {
                if (gdiName.Length > 0)
                {
                    DISPLAY_DEVICE dd = NewDisplayDevice();
                    if (EnumDisplayDevices(gdiName, 0, ref dd, EDD_GET_DEVICE_INTERFACE_NAME))
                    {
                        id = (dd.DeviceID == null ? "" : dd.DeviceID.Trim());
                        name = (dd.DeviceString == null ? "" : dd.DeviceString.Trim());
                    }
                    if (id.Length == 0)
                    {
                        DISPLAY_DEVICE dd2 = NewDisplayDevice();
                        if (EnumDisplayDevices(gdiName, 0, ref dd2, 0))
                        {
                            id = (dd2.DeviceID == null ? "" : dd2.DeviceID.Trim());
                            if (name.Length == 0)
                            {
                                name = (dd2.DeviceString == null ? "" : dd2.DeviceString.Trim());
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            if (id.Length == 0)
            {
                id = gdiName.Length > 0 ? "GDI:" + gdiName : "GDI:UNNAMED";
            }
            if (name.Length == 0)
            {
                name = gdiName.Length > 0 ? gdiName : "显示器";
            }
        }

        private static DISPLAY_DEVICE NewDisplayDevice()
        {
            DISPLAY_DEVICE dd = new DISPLAY_DEVICE();
            dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            dd.DeviceName = "";
            dd.DeviceString = "";
            dd.DeviceID = "";
            dd.DeviceKey = "";
            return dd;
        }

        private static bool RectEquals(RECT a, RECT b)
        {
            return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
        }

        private static bool RectContains(RECT r, int x, int y)
        {
            return x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom;
        }
    }
}
