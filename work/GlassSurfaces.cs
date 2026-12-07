using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

internal sealed class GlassSurfaces
{
    struct Rect { public int left, top, right, bottom; }
    delegate bool EnumWindow(IntPtr window, IntPtr state);
    [DllImport("user32")] static extern bool EnumChildWindows(IntPtr parent, EnumWindow callback, IntPtr state);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32")] static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder buffer, int length);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    static string ClassName(IntPtr window) {
        var name = new StringBuilder(100);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    static Rectangle Bounds(IntPtr window) {
        Rect r;
        return GetWindowRect(window, out r) ? Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom) : Rectangle.Empty;
    }

    static IntPtr WallpaperHost(Rectangle area) {
        IntPtr host = IntPtr.Zero;
        EnumChildWindows(IntPtr.Zero, delegate(IntPtr top, IntPtr ignored) {
            string name = ClassName(top);
            if (name != "Progman" && name != "WorkerW") return true;
            EnumChildWindows(top, delegate(IntPtr child, IntPtr unused) {
                if (ClassName(child).StartsWith("WPE", StringComparison.Ordinal) &&
                    IsWindowVisible(child) && area.IntersectsWith(Bounds(child))) {
                    host = GetParent(child);
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return host == IntPtr.Zero;
        }, IntPtr.Zero);
        return host;
    }

    static bool DrawWindow(Graphics target, IntPtr window, Rectangle area, Size size) {
        var bounds = Bounds(window);
        var part = Rectangle.Intersect(bounds, area);
        if (part.IsEmpty || part.Width <= 0 || part.Height <= 0 || (long)bounds.Width*bounds.Height > 36000000) return false;
        // PrintWindow draws in physical window coordinates. RGB also handles applications that leave alpha unset.
        using (var frame = new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppRgb))
        using (var g = Graphics.FromImage(frame)) {
            var dc = g.GetHdc();
            bool ok;
            try { ok = PrintWindow(window,dc,2); } finally { g.ReleaseHdc(dc); }
            if (!ok || Bounds(window)!=bounds) return false;
            float sx = (float)size.Width/area.Width, sy = (float)size.Height/area.Height;
            target.DrawImage(frame,new RectangleF((part.X-area.X)*sx,(part.Y-area.Y)*sy,part.Width*sx,part.Height*sy),
                new RectangleF(part.X-bounds.X,part.Y-bounds.Y,part.Width,part.Height),GraphicsUnit.Pixel);
            return true;
        }
    }

    byte[] previousPixels;
    bool awaitingNeutralFrame;
    static bool IsFlatNeutral(byte[] pixels){
        int low=255,high=0;
        for(int i=0;i<pixels.Length;i+=4){
            int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
            low=Math.Min(low,Math.Min(r,Math.Min(g,b)));
            high=Math.Max(high,Math.Max(r,Math.Max(g,b)));
            if(high-low>20)return false;
        }
        return true;
    }
    int previousRevision;
    Rectangle previousArea;

    internal Bitmap Capture(IntPtr watcher, Rectangle area, bool live, int revision, out bool unchanged) {
        unchanged=false;
        var layers = new List<IntPtr>();
        bool covered = false;
        if (live) {
            var seen = new HashSet<IntPtr>();
            for (var w=GetWindow(watcher,2); w!=IntPtr.Zero && seen.Add(w); w=GetWindow(w,2)) {
                if (!IsWindowVisible(w) || IsIconic(w)) continue;
                var bounds = Bounds(w);
                if (!bounds.IntersectsWith(area)) continue;
                string name=ClassName(w);
                if (name=="Progman" || name=="WorkerW") continue;
                int cloaked;
                if (DwmGetWindowAttribute(w,14,out cloaked,4)==0 && cloaked!=0) continue;
                layers.Add(w);
                if (bounds.Contains(area)) { covered=true; break; }
            }
        }
        IntPtr wallpaper=covered?IntPtr.Zero:WallpaperHost(area);
        if (layers.Count==0 && wallpaper==IntPtr.Zero) return null;
        using (var small = new Bitmap(Math.Max(2,area.Width/18),Math.Max(2,area.Height/18)))
        using (var g=Graphics.FromImage(small)) {
            g.Clear(SystemColors.Desktop);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            bool drawn=wallpaper!=IntPtr.Zero && DrawWindow(g,wallpaper,area,small.Size);
            for(int i=layers.Count-1;i>=0;i--) {
                if(!DrawWindow(g,layers[i],area,small.Size)){unchanged=true;return null;}
                drawn=true;
            }
            if (!drawn) return null;
            g.Flush();
            var bits=small.LockBits(new Rectangle(Point.Empty,small.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] pixels=new byte[bits.Stride*small.Height];
            try { Marshal.Copy(bits.Scan0,pixels,0,pixels.Length); }
            finally { small.UnlockBits(bits); }
            unchanged=previousArea==area && previousRevision==revision && previousPixels!=null &&
                System.Linq.Enumerable.SequenceEqual(previousPixels,pixels);
            if(unchanged){awaitingNeutralFrame=false;return null;}
            // A window being moved can briefly supply a featureless gray paint surface.
            // Require a second neutral capture before displaying a transition to that surface.
            if(live && !unchanged && previousArea==area && previousRevision==revision &&
                previousPixels!=null && IsFlatNeutral(pixels) && !IsFlatNeutral(previousPixels) && !awaitingNeutralFrame){
                awaitingNeutralFrame=true;unchanged=true;return null;
            }
            awaitingNeutralFrame=false;
            previousArea=area;
            previousRevision=revision;
            previousPixels=pixels;
            var background=new Bitmap(area.Width,area.Height);
            using(var output=Graphics.FromImage(background))
            using(var edge=new ImageAttributes())
            using(var tint=new SolidBrush(Color.FromArgb(94,23,28,36))) {
                edge.SetWrapMode(WrapMode.TileFlipXY);
                output.InterpolationMode=InterpolationMode.HighQualityBicubic;
                output.DrawImage(small,new Rectangle(Point.Empty,background.Size),0,0,small.Width,small.Height,GraphicsUnit.Pixel,edge);
                output.FillRectangle(tint,0,0,area.Width,area.Height);
            }
            return background;
        }
    }
}
