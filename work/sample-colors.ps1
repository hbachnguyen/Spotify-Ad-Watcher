$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class ColorProbe {
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int index);
}
'@
[void][ColorProbe]::SetThreadDpiAwarenessContext([IntPtr](-4))
$window = (Get-Process SpotifyAdWatcher).MainWindowHandle
$scale = [ColorProbe]::GetDpiForWindow($window) / 96.0
$bitmap = [Drawing.Bitmap]::new([int](500*$scale),[int](447*$scale))
$g = [Drawing.Graphics]::FromImage($bitmap)
$dc = $g.GetHdc()
try { if (![ColorProbe]::PrintWindow($window,$dc,2)) { throw 'Window capture failed' } }
finally { $g.ReleaseHdc($dc); $g.Dispose() }
"Window background: " + $bitmap.GetPixel([int](15*$scale),[int](70*$scale)).Name
"Button fill: " + $bitmap.GetPixel([int](40*$scale),[int](398*$scale)).Name
"Layered window: " + [bool]([ColorProbe]::GetWindowLong($window,-20) -band 0x80000)
$bitmap.Dispose()
