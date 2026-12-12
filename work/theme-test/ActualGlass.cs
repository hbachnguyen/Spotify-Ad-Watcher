using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
class ActualGlass {
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    static IEnumerable<Control> Tree(Control f){
        return f.Controls.Cast<Control>().SelectMany(x=>new[]{x}.Concat(Tree(x)));
    }
    static void Pump(int n=33){
        for(int i=0;i<n;i++){Application.DoEvents();Thread.Sleep(20);}
    }
    static void Snap(Form f,string name){
        using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
        using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(f.PointToScreen(Point.Empty),Point.Empty,b.Size);

            
            int min=255,max=0;
            for(int i=10;i<50;i++){int v=b.GetPixel(i,b.Height-100).R;min=Math.Min(min,v);max=Math.Max(max,v);}
            int left=b.GetPixel(100,110).R,right=b.GetPixel(b.Width-100,110).R;
            if(f.Opacity!=1)throw new Exception("Window is translucent");
            if(name=="first" || name=="flipped"){
                var cover=Tree(f).OfType<AlbumCover>().Single();
                int step=cover.SleeveSize/4;
                int y=cover.Bottom-2*step;
                var dark=b.GetPixel(cover.Left+step,y);
                var light=b.GetPixel(cover.Left+3*step,y);
                Console.WriteLine("cover "+dark+" "+light);
                if(Math.Max(dark.R,Math.Max(dark.G,dark.B))>2 || Math.Min(light.R,Math.Min(light.G,light.B))<253)
                    throw new Exception("Artwork leaked backdrop");
            }
            if(name=="opaque"){
                if(left!=25 || right!=25)throw new Exception("Failed to return to Midnight");
            }else if(f.BackColor.ToArgb()==Color.Black.ToArgb()){
                if((name=="first"?left-right:right-left)<12)throw new Exception("Backdrop did not respond: "+name);
                if(max-min>10)throw new Exception("Unexpected stripe contrast: "+name);
                Console.Write("acrylic stripe range "+(max-min)+" ");
            }else if(left!=36 || right!=36)throw new Exception("Bad solid fallback");
            Console.WriteLine(name+" "+b.GetPixel(100,110)+" "+b.GetPixel(b.Width-100,110));
        }
    }
    static void WaitFrame(WatcherWindow f,Image previous){
        for(int i=0;i<200 && (f.BackgroundImage==null || f.BackgroundImage==previous);i++)Pump(1);
        if(f.BackgroundImage==null || f.BackgroundImage==previous)throw new Exception("Wallpaper did not refresh");
        Pump(10);DwmFlush();DwmFlush();
    }
    static Color Pixel(WatcherWindow f){
        using(var b=new Bitmap(1,1))
        using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(f.PointToScreen(new Point(100,110)),Point.Empty,b.Size);
            return b.GetPixel(0,0);
        }
    }
    static void TestWallpaper(WatcherWindow f,Form back,string path){
        var dots=Tree(f).OfType<Button>().Single(x=>x.AccessibleName=="Frosted Glass options");
        dots.PerformClick();Pump(10);
        var menu=dots.ContextMenuStrip;
        if(!menu.Visible || !((ToolStripMenuItem)menu.Items[0]).Checked)throw new Exception("Live menu");
        menu.Items[1].PerformClick();menu.Close();
        WaitFrame(f,null);
        if(File.ReadAllLines(path)[2]!="wallpaper" || f.Opacity!=1)throw new Exception("Wallpaper selection");
                var before=(Bitmap)f.BackgroundImage;
        var screen=Pixel(f);
        if(before.GetPixel(100,110).ToArgb()!=screen.ToArgb())throw new Exception("Incorrect wallpaper surface "+screen+" vs "+before.GetPixel(100,110));
        var detail=before.GetPixel(178,130);
        back.Refresh();DwmFlush();DwmFlush();
        if(screen!=Pixel(f))throw new Exception("Wallpaper is showing other windows");
        var loc=f.Location;
        f.Left+=48; WaitFrame(f,before);
        var after=(Bitmap)f.BackgroundImage;
        if(after.GetPixel(130,130)!=detail)throw new Exception("Crop moved with window");
        f.Location=loc;WaitFrame(f,after);
        var restored=f.BackgroundImage;
        f.WindowState=FormWindowState.Minimized;Pump(12);f.Reveal();WaitFrame(f,restored);
        restored=f.BackgroundImage;f.Hide();Pump(6);f.Reveal();WaitFrame(f,restored);
        using(var other=new WatcherWindow()){
            other.BindHistory(new History());
            if(!other.TopMost)throw new Exception("Pin lost");
            other.Show(f);WaitFrame(other,null);
        }
        f.Activate();Pump(10);
        dots.PerformClick();Pump(12);
        if(!((ToolStripMenuItem)menu.Items[1]).Checked)throw new Exception("Wallpaper menu");

        Console.WriteLine("Wallpaper menu, opacity, alignment, restore and reopen passed: "+screen);
        menu.Items[0].PerformClick();menu.Close();Pump();
        if(f.BackgroundImage!=null || File.ReadAllLines(path)[2]!="live")throw new Exception("Live selection");
        Snap(f,"live again");
    }

    [STAThread] static int Main(){
        string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
        Directory.CreateDirectory(data);
        string path=Path.Combine(data,"appearance.txt");
        byte[] saved=File.Exists(path)?File.ReadAllBytes(path):null;
        try{
        File.WriteAllLines(path,new[]{"Frosted Glass","","pinned"});
        bool flip=false;
        using(var back=new Form{BackColor=Color.Red,FormBorderStyle=FormBorderStyle.None,
            StartPosition=FormStartPosition.CenterScreen,Size=new Size(920,950),TopMost=true})
        using(var f=new WatcherWindow()){
            back.Paint+=(s,e)=>{var g=e.Graphics;g.Clear(flip?Color.Blue:Color.Red);g.FillRectangle(flip?Brushes.Red:Brushes.Blue,460,0,460,950);for(int i=0;i<920;i+=12){g.FillRectangle(Brushes.White,i,475,6,475);g.FillRectangle(Brushes.Black,i+6,475,6,475);}};
            back.Show();var history=new History();f.BindHistory(history);f.Present("Watching Spotify","Sample artist - Sample song",false);var art=new Bitmap(100,100);
            using(var paint=Graphics.FromImage(art)){
                paint.Clear(Color.Black);
                paint.FillRectangle(Brushes.White,50,0,50,100);
            }
            f.SetCover(art);f.ShowStats(new Statistics(Path.Combine(data,"test.xml")),null);f.Show(back);Pump();Snap(f,"first");
            flip=true;back.Refresh();DwmFlush();DwmFlush();Snap(f,"flipped");
            var buttons=Tree(f).OfType<Button>().ToList();
            var tile=buttons.Single(x=>x.Text=="Frosted Glass");
            tile.Parent.Show();tile.Parent.BringToFront();Pump();Snap(f,"tiles");TestWallpaper(f,back,path);
            buttons.Single(x=>x.Text=="Midnight").PerformClick();Pump();Snap(f,"opaque");
            tile.PerformClick();Pump();Snap(f,"again");
            f.WindowState=FormWindowState.Minimized;Pump(12);f.Reveal();Pump();Snap(f,"restore");
            f.Hide();Pump(12);f.Reveal();Pump();Snap(f,"tray");
            tile.Parent.Hide();
            var rows=Tree(f).OfType<HistoryRows>().Single();
            rows.Parent.Show();rows.Parent.BringToFront();Pump(15);Snap(f,"history");
            
        }
        return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(saved==null)File.Delete(path);else File.WriteAllBytes(path,saved);}
    }
}


