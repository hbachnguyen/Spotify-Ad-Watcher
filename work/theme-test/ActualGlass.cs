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
    static void Pump(){
        for(int i=0;i<10;i++){Application.DoEvents();Thread.Sleep(20);}
    }
    static Color Sample(Point p){
        using(var b=new Bitmap(1,1))
        using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(p,Point.Empty,b.Size);
            return b.GetPixel(0,0);
        }
    }
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static bool Tinted(WatcherWindow f){
        return f.BackgroundImage==null && Math.Abs(f.Opacity-235.0/255)<.001 &&
            f.BackColor.ToArgb()==Color.FromArgb(36,36,40).ToArgb();
    }
    [STAThread] static int Main(){
        string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
        Directory.CreateDirectory(data);
        string path=Path.Combine(data,"appearance.txt");
        var saved=File.Exists(path)?File.ReadAllBytes(path):null;
        const string image="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.png";
        try{
            foreach(string source in new[]{"wallpaper","live","tint"}){
                bool pinned=source!="wallpaper";
                File.WriteAllLines(path,new[]{"Frosted Glass",image,source,pinned?"pinned":"unpinned"});
                using(var f=new WatcherWindow()){
                    f.BindHistory(new History());
                    Check(Tinted(f) && f.TopMost==pinned,"legacy "+source);
                }
            }
            using(var back=new Form{BackColor=Color.Red,FormBorderStyle=FormBorderStyle.None,
                StartPosition=FormStartPosition.CenterScreen,Size=new Size(880,900),TopMost=true})
            using(var f=new WatcherWindow()){
                back.Show();f.BindHistory(new History());f.Show();f.Activate();Pump();
                var point=f.PointToScreen(new Point(20,100));
                var red=Sample(point);
                // Only repaint the other window. Don't pump watcher events between samples.
                back.BackColor=Color.Blue;back.Refresh();DwmFlush();DwmFlush();
                var blue=Sample(point);
                Console.WriteLine(red+" -> "+blue);
                Check(red.R-blue.R>=15 && blue.B-red.B>=15,"compositor update without watcher event loop");
                f.WindowState=FormWindowState.Minimized;Pump();f.Reveal();Pump();
                Check(Tinted(f) && Sample(point)==blue,"minimize/restore");
                f.Hide();Pump();f.Reveal();Pump();
                Check(Tinted(f) && Sample(point)==blue,"tray/restore");
                var buttons=Tree(f).OfType<Button>().ToList();
                var tile=buttons.Single(x=>x.Text=="Frosted Glass");
                tile.Parent.Show();tile.Parent.BringToFront();
                Check(!buttons.Any(x=>x.AccessibleName=="Frosted Glass options"),"no mode selector");
                buttons.Single(x=>x.Text=="Midnight").PerformClick();Pump();
                Check(f.Opacity==1,"opaque theme");
                tile.PerformClick();Pump();
                Check(Tinted(f),"direct glass tile");
                Check(File.ReadAllLines(path).SequenceEqual(new[]{"Frosted Glass",image,"pinned"}),"save settings");
            }
            using(var f=new WatcherWindow()){
                f.BindHistory(new History());
                Check(Tinted(f) && f.TopMost,"reopen");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(saved==null)File.Delete(path);else File.WriteAllBytes(path,saved);}
    }
}
