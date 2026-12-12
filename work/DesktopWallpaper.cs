using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class DesktopWallpaper
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
        void GetMonitorDevicePathCount(out uint count);
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out NativeRect bounds);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { internal int left, top, right, bottom; }

    internal static string ForScreen(Rectangle screen)
    {
        IDesktopWallpaper desktop = null;
        try {
            desktop = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
            uint count;
            desktop.GetMonitorDevicePathCount(out count);
            for (uint i = 0; i < count; i++) {
                string monitor;
                NativeRect r;
                desktop.GetMonitorDevicePathAt(i, out monitor);
                desktop.GetMonitorRECT(monitor, out r);
                if (screen.Left == r.left && screen.Top == r.top) {
                    string path;
                    desktop.GetWallpaper(monitor, out path);
                    return path;
                }
            }
        } catch (UnauthorizedAccessException) {
            // Restricted desktops can deny COM activation. Use the same wallpaper fallback.
        } catch (COMException) {
            // Fall back to the shell's cached wallpaper when the desktop service is unavailable.
        } finally {
            if (desktop != null) Marshal.ReleaseComObject(desktop);
        }
        return null;
    }
}

