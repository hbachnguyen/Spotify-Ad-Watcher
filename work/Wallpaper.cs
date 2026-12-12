using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using Microsoft.Win32;

internal sealed partial class WatcherWindow
{
    bool useWallpaper;
    bool WallpaperMode { get { return Glass && useWallpaper; } }
    bool CanShowWallpaper { get { return WallpaperMode && Visible && IsHandleCreated &&
        !IsDisposed && !Disposing && WindowState!=FormWindowState.Minimized &&
        ClientSize.Width>0 && ClientSize.Height>0; } }

    readonly Timer wallpaperDelay=new Timer{Interval=150};
    readonly List<FileSystemWatcher> wallpaperFiles=new List<FileSystemWatcher>();
    int wallpaperVersion;
    bool renderingWallpaper, pendingWallpaper;
    Bitmap wallpaperFrame;

    void InstallWallpaper(){
        wallpaperDelay.Tick+=delegate{wallpaperDelay.Stop();RefreshWallpaper();};
        VisibleChanged+=delegate{ScheduleWallpaper();};
        LocationChanged+=delegate{ScheduleWallpaper();};
        Resize+=delegate{ScheduleWallpaper();};
        Disposed+=delegate{
            wallpaperVersion++;
            wallpaperDelay.Dispose();
            StopWatchingFiles();
            if(wallpaperFrame!=null)wallpaperFrame.Dispose();
        };
    }
    void StopWatchingFiles(){
        foreach(var watch in wallpaperFiles)watch.Dispose();
        wallpaperFiles.Clear();
    }
    // Coalesce display changes and multi-step file replacements. No periodic
    // wakeups, screen capture or background work while the form is hidden.
    void ScheduleWallpaper(){
        if(IsDisposed || Disposing)return;
        wallpaperVersion++;
        pendingWallpaper=false;
        wallpaperDelay.Stop();
        if(!CanShowWallpaper){StopWatchingFiles();return;}
        wallpaperDelay.Start();
    }
    void WatchWallpaperFiles(IEnumerable<string> paths){
        StopWatchingFiles();
        foreach(var path in paths.Where(p=>!String.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase)){
            FileSystemWatcher watch=null;
            try{
                watch=new FileSystemWatcher(Path.GetDirectoryName(path),Path.GetFileName(path));
                watch.SynchronizingObject=this;
                watch.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size;
                watch.Changed+=delegate{ScheduleWallpaper();};
                watch.Renamed+=delegate{ScheduleWallpaper();};
                watch.Created+=delegate{ScheduleWallpaper();};
                watch.Deleted+=delegate{ScheduleWallpaper();};
                watch.EnableRaisingEvents=true;
                wallpaperFiles.Add(watch);
            }catch(Exception ex){
                if(watch!=null)watch.Dispose();
                if(!(ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException ||
                    ex is System.ComponentModel.Win32Exception))throw;
            }
        }
    }

    async void RefreshWallpaper(){
        if(!CanShowWallpaper)return;
        if(renderingWallpaper){pendingWallpaper=true;return;}
        renderingWallpaper=true;
        int version=wallpaperVersion;
        var area=RectangleToScreen(ClientRectangle);
        Bitmap next=null;
        try{
            var plan=WallpaperPlan.Current(area);
            WatchWallpaperFiles(plan.Panels.Select(p=>p.Path).Concat(new[]{WallpaperPlan.CachedPath}));
            next=await System.Threading.Tasks.Task.Run(()=>plan.Render(area));
            if(!CanShowWallpaper || version!=wallpaperVersion || RectangleToScreen(ClientRectangle)!=area)return;
            var previous=wallpaperFrame;
            BackgroundImage=wallpaperFrame=next;
            next=null;
            if(previous!=null)previous.Dispose();
            Invalidate(true);
        }catch(Exception ex){
            // A provider may temporarily lock its file during a switch. Retain
            // the previous frame until the next notification.
            if(!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException))throw;
        }finally{
            if(next!=null)next.Dispose();
            renderingWallpaper=false;
            if(pendingWallpaper && CanShowWallpaper){pendingWallpaper=false;RefreshWallpaper();}
        }
    }

    void PrepareBackground(){
        var old=BackgroundImage;
        if(!WallpaperMode || old!=wallpaperFrame){
            BackgroundImage=null;
            wallpaperFrame=null;
            if(old!=null)old.Dispose();
        }
        ScheduleWallpaper();
    }
}

internal sealed class WallpaperPlan
{
    internal sealed class Panel {
        internal Rectangle Bounds;
        internal string Path;
    }
    internal readonly List<Panel> Panels=new List<Panel>();
    internal string Style;
    internal Color DesktopColor;
    internal static readonly string CachedPath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");

    internal static WallpaperPlan Current(Rectangle area){
        const string key=@"HKEY_CURRENT_USER\Control Panel\Desktop";
        var plan=new WallpaperPlan();
        plan.Style=Convert.ToString(Registry.GetValue(key,"TileWallpaper","0"))=="1" ? "tile" :
            Convert.ToString(Registry.GetValue(key,"WallpaperStyle","10"));
        plan.DesktopColor=SystemColors.Desktop;
        foreach(var screen in Screen.AllScreens){
            if(!area.IntersectsWith(screen.Bounds))continue;
            string path=DesktopWallpaper.ForScreen(screen.Bounds);
            if(!File.Exists(path))path=Registry.GetValue(key,"WallPaper","") as string;
            if(!String.IsNullOrEmpty(path) && !File.Exists(path))path=CachedPath;
            bool shared=plan.Style=="22" || plan.Style=="tile";
            plan.Panels.Add(new Panel{Path=path,Bounds=shared?SystemInformation.VirtualScreen:screen.Bounds});
            if(shared)break;
        }
        return plan;
    }

    // Work in desktop coordinates before cropping. A window move changes
    // the crop, never the scale or origin of the underlying wallpaper.
    internal Bitmap Render(Rectangle area){
        var frame=new Bitmap(area.Width,area.Height);
        try{
            using(var g=Graphics.FromImage(frame)){
                g.Clear(DesktopColor);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                foreach(var panel in Panels){
                    if(String.IsNullOrEmpty(panel.Path))continue;
                    var screen=panel.Bounds;
                    using(var file=new FileStream(panel.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    using(var image=Image.FromStream(file))
                    using(var small=new Bitmap(Math.Max(1,screen.Width/24),Math.Max(1,screen.Height/24))){
                        using(var down=Graphics.FromImage(small)){
                            down.Clear(DesktopColor);
                            down.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            down.PixelOffsetMode=PixelOffsetMode.Half;
                            down.ScaleTransform((float)small.Width/screen.Width,(float)small.Height/screen.Height);
                            if(Style=="tile"){
                                using(var tile=new TextureBrush(image,WrapMode.Tile)){
                                    tile.TranslateTransform(-screen.X,-screen.Y);
                                    down.FillRectangle(tile,0,0,screen.Width,screen.Height);
                                }
                            }else{
                                float sx=(float)screen.Width/image.Width,sy=(float)screen.Height/image.Height;
                                float scale=Style=="0"?1:Style=="6"?Math.Min(sx,sy):Math.Max(sx,sy);
                                float width=Style=="2"?screen.Width:image.Width*scale;
                                float height=Style=="2"?screen.Height:image.Height*scale;
                                down.DrawImage(image,(screen.Width-width)/2,(screen.Height-height)/2,width,height);
                            }
                        }
                        using(var edges=new ImageAttributes()){
                            edges.SetWrapMode(WrapMode.TileFlipXY);
                            g.DrawImage(small,new Rectangle(screen.X-area.X,screen.Y-area.Y,screen.Width,screen.Height),
                                0,0,small.Width,small.Height,GraphicsUnit.Pixel,edges);
                        }
                    }
                }
                using(var tint=new SolidBrush(Color.FromArgb(179,36,36,40)))
                    g.FillRectangle(tint,0,0,area.Width,area.Height);
            }
            return frame;
        }catch{frame.Dispose();throw;}
    }
}
