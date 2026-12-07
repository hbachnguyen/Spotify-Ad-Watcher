using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
class LogoCheck {
 static string Frame(Control c) { using (var bmp=new Bitmap(c.Width,c.Height)) { c.DrawToBitmap(bmp,c.ClientRectangle); return string.Join(",",from y in Enumerable.Range(0,c.Height) from x in Enumerable.Range(0,c.Width) select bmp.GetPixel(x,y).ToArgb()); } }
 static void Pump() { for(int i=0;i<18;i++){ Application.DoEvents(); Thread.Sleep(10); } }
 [STAThread] static int Main(){ using(var w=new WatcherWindow()){w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-3000,-3000);w.Show();var logo=w.Controls.Cast<Control>().Single(c=>c.GetType().Name=="LogoPanel");string initial=Frame(logo); w.Animate(Motion.Play);Pump();w.Animate(Motion.Hold);string held=Frame(logo);Pump();if(initial==held || held!=Frame(logo))return 1; w.Animate(Motion.Play);Pump();if(Frame(logo)==held)return 2;w.Animate(Motion.Rest);if(Frame(logo)!=initial)return 3;Console.WriteLine("Verified rendered play, hold, resume, and original logo frames.");return 0;}}
}
