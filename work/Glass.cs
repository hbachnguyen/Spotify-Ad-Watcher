using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed partial class WatcherWindow
{
    void InstallGlassRefresh(){
        var timer=new System.Windows.Forms.Timer{Interval=4000};
        timer.Tick+=delegate{if(Visible && Glass)RefreshGlass(false);};
        timer.Start();Disposed+=delegate{timer.Dispose();};
        Shown+=delegate{if(Glass)RefreshGlass(true);};
    }
    string wallpaperStamp;
    bool Glass { get { return names[theme]=="Frosted Glass"; } }
    void RefreshGlass(bool force){
        if(!Glass || ClientSize.Width<1 || ClientSize.Height<1)return;
        string path=Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","") as string;
        if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
        var screen=Screen.FromControl(this).Bounds;
        var pos=PointToScreen(Point.Empty);
        string stamp=path+"|"+File.GetLastWriteTimeUtc(path).Ticks+"|"+screen+"|"+pos+"|"+ClientSize;
        if(!force && stamp==wallpaperStamp)return;
        var bitmap=new Bitmap(ClientSize.Width,ClientSize.Height);
        using(var g=Graphics.FromImage(bitmap)){
            g.Clear(SystemColors.Desktop);
            try{
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var image=Image.FromStream(file))
                using(var blur=new Bitmap(Math.Max(4,screen.Width/32),Math.Max(4,screen.Height/32))){
                    using(var small=Graphics.FromImage(blur)){
                        small.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        float z=Math.Max((float)blur.Width/image.Width,(float)blur.Height/image.Height);
                        float w=image.Width*z,h=image.Height*z;
                        small.DrawImage(image,(blur.Width-w)/2,(blur.Height-h)/2,w,h);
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
        wallpaperStamp=stamp;Invalidate(true);
    }
}
