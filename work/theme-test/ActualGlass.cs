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
    static void Pump(int n=22){
        for(int i=0;i<n;i++){Application.DoEvents();Thread.Sleep(20);}
    }
    static void Snap(Form f,string name){
        using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
        using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(f.PointToScreen(Point.Empty),Point.Empty,b.Size);

            
            int min=255,max=0;
            for(int i=10;i<50;i++){int v=b.GetPixel(i,b.Height-100).R;min=Math.Min(min,v);max=Math.Max(max,v);}
            int left=b.GetPixel(100,110).R,right=b.GetPixel(b.Width-100,110).R;
            if(name=="opaque"){
                if(f.Opacity!=1 || left!=25 || right!=25)throw new Exception("Failed to return to Midnight");
            }else{
                bool fallback=f.Opacity<1;
                if((name=="first"?left-right:right-left)<12)throw new Exception("Backdrop did not respond: "+name);
                if(fallback ? max-min<12 : max-min>12)throw new Exception("Unexpected stripe contrast: "+name);
                Console.Write((fallback?"tint":"acrylic")+" stripe range "+(max-min)+" ");
            }
            Console.WriteLine(name+" "+b.GetPixel(100,110)+" "+b.GetPixel(b.Width-100,110));
        }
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
            back.Show();var history=new History();f.BindHistory(history);f.Present("Watching Spotify","Sample artist - Sample song",false);f.SetCover(f.Icon.ToBitmap());f.ShowStats(new Statistics(Path.Combine(data,"test.xml")),null);f.Show(back);Pump();Snap(f,"first");
            flip=true;back.Refresh();DwmFlush();DwmFlush();Snap(f,"flipped");
            var buttons=Tree(f).OfType<Button>().ToList();
            var tile=buttons.Single(x=>x.Text=="Frosted Glass");
            tile.Parent.Show();tile.Parent.BringToFront();Pump();Snap(f,"tiles");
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
