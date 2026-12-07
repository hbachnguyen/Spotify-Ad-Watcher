using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed partial class WatcherWindow
{
    bool liveGlass, capturing;
    bool forceRefreshPending;
    int revision;
    DateTime nextFrame;
    readonly GlassSurfaces glassCapture=new GlassSurfaces();
    readonly Timer glassTimer=new Timer();
    DateTime lastGoodFrame;
    void ResetGlass(){revision++;glassTimer.Stop();}
    void InstallGlassRefresh(){
        glassTimer.Tick+=delegate{if(DateTime.UtcNow>=nextFrame)RefreshGlass(false);};
        Disposed+=delegate{glassTimer.Dispose();revision++;};
        EventHandler sync=delegate{
            if(Disposing || IsDisposed)return;
            if(Visible && WindowState!=FormWindowState.Minimized && Glass)RefreshGlass(true);
            else ResetGlass();
        };
        VisibleChanged+=sync;
        Resize+=sync;
    }
    string wallpaperStamp;
    bool Glass { get { return names[theme]=="Frosted Glass"; } }
    async void RefreshGlass(bool force){
        if(force){revision++;nextFrame=DateTime.MinValue;}
        if(!Visible || WindowState==FormWindowState.Minimized){glassTimer.Stop();return;}
        if(Visible && Glass){glassTimer.Interval=liveGlass?64:10000;glassTimer.Start();}
        if(capturing){forceRefreshPending|=force;return;}
        forceRefreshPending=false;
        if(!Glass || !Visible || !IsHandleCreated || ClientSize.Width<1 || ClientSize.Height<1)return;
        int generation=revision;
        var area=RectangleToScreen(ClientRectangle);
        var window=Handle;
        bool live=liveGlass;
        capturing=true;
        Bitmap frame=null;
        try{
            bool unchanged=false;
            frame=await System.Threading.Tasks.Task.Run(()=>glassCapture.Capture(window,area,live,generation,out unchanged));
            if(IsDisposed || Disposing || !Visible || WindowState==FormWindowState.Minimized || generation!=revision || !Glass || RectangleToScreen(ClientRectangle)!=area)return;
            if(unchanged){lastGoodFrame=DateTime.UtcNow;return;}
            if(frame==null){
                if(BackgroundImage!=null && DateTime.UtcNow-lastGoodFrame<TimeSpan.FromSeconds(1))return;
                revision++;
                RenderStaticWallpaper(force);
                nextFrame=DateTime.UtcNow.AddSeconds(2);
            }else{
                var old=BackgroundImage;BackgroundImage=frame;frame=null;
                if(old!=null)old.Dispose();
                wallpaperStamp=null;
                lastGoodFrame=DateTime.UtcNow;
            }
        }catch(System.Runtime.InteropServices.ExternalException){nextFrame=DateTime.UtcNow.AddSeconds(1);}
        finally{
            if(frame!=null)frame.Dispose();
            capturing=false;
            if(generation!=revision && forceRefreshPending && !IsDisposed && !Disposing && Visible && Glass && WindowState!=FormWindowState.Minimized)
                RefreshGlass(true);
        }
    }
    void RenderStaticWallpaper(bool force){
        var display=Screen.FromControl(this).Bounds;
        string path=DesktopWallpaper.ForScreen(display);
        if(!File.Exists(path))path=Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","") as string;
        if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
        string style=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallpaperStyle","10"));
        bool tiled=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","TileWallpaper","0"))=="1";
        var screen=style=="22"?SystemInformation.VirtualScreen:display;
        var pos=PointToScreen(Point.Empty);
        byte[] data=null;
        try{data=File.ReadAllBytes(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        string digest="";
        if(data!=null)using(var hash=System.Security.Cryptography.SHA256.Create())digest=Convert.ToBase64String(hash.ComputeHash(data));
        string stamp=digest+"|"+screen+"|"+pos+"|"+ClientSize+"|"+style+"|"+tiled+"|"+SystemColors.Desktop.ToArgb();
        if(!force && BackgroundImage!=null && stamp==wallpaperStamp)return;
        // Re-read the wallpaper even when a provider reuses the same path and timestamp.
        var bitmap=new Bitmap(ClientSize.Width,ClientSize.Height);
        using(var g=Graphics.FromImage(bitmap)){
            g.Clear(SystemColors.Desktop);
            try{
                if(data!=null)using(var file=new MemoryStream(data))
                using(var image=Image.FromStream(file))
                using(var blur=new Bitmap(Math.Max(4,screen.Width/32),Math.Max(4,screen.Height/32))){
                    using(var small=Graphics.FromImage(blur)){
                        small.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        float z=Math.Max((float)blur.Width/image.Width,(float)blur.Height/image.Height);
                        float w=image.Width*z,h=image.Height*z;
                    if(style=="6"){z=Math.Min((float)blur.Width/image.Width,(float)blur.Height/image.Height);w=image.Width*z;h=image.Height*z;}
                    if(style=="2"){w=blur.Width;h=blur.Height;}
                    if(style=="0"){w=(float)image.Width*blur.Width/screen.Width;h=(float)image.Height*blur.Height/screen.Height;}
                    small.Clear(SystemColors.Desktop);
                        if(tiled){
                            small.ScaleTransform((float)blur.Width/screen.Width,(float)blur.Height/screen.Height);
                            using(var brush=new TextureBrush(image,WrapMode.Tile))small.FillRectangle(brush,0,0,screen.Width,screen.Height);
                        }else small.DrawImage(image,(blur.Width-w)/2,(blur.Height-h)/2,w,h);
                    }
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(blur,screen.X-pos.X,screen.Y-pos.Y,screen.Width,screen.Height);
                }
            }catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}catch(OutOfMemoryException){}
            using(var veil=new LinearGradientBrush(ClientRectangle,Color.FromArgb(135,30,34,41),Color.FromArgb(180,23,26,33),65f))
                g.FillRectangle(veil,ClientRectangle);
            using(var edge=new Pen(Color.FromArgb(52,255,255,255)))g.DrawRectangle(edge,0,0,Width-1,Height-1);
        }
        var previous=BackgroundImage;BackgroundImage=bitmap;if(previous!=null)previous.Dispose();
        wallpaperStamp=stamp;
    }
}
