using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
class CoverCheck {
 static Bitmap Solid(Color c){var b=new Bitmap(64,64);using(var g=Graphics.FromImage(b))g.Clear(c);return b;}
 static Color Sample(AlbumCover c,int x){using(var b=new Bitmap(64,64)){c.DrawToBitmap(b,new Rectangle(0,0,64,64));return b.GetPixel(x,32);}}
 static void Wait(int ms){Thread.Sleep(ms);Application.DoEvents();}
 [STAThread] static int Main(){using(var f=new Form()){var c=new AlbumCover{Size=new Size(64,64)};f.Controls.Add(c);f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-3000,-3000);f.Show();c.Replace(Solid(Color.Red));Wait(260);c.Replace(Solid(Color.Blue));Wait(100);var mix=Sample(c,32);if(mix.R<10||mix.B<10)return 1;c.Replace(Solid(Color.Red));Wait(260);if(Sample(c,32).R<250)return 2;c.SetPaused(true);Wait(260);if(Sample(c,0).G<250)return 3;c.SetPaused(false);Wait(260);if(Sample(c,0).G>10)return 4;Console.WriteLine("Cover crossfade, interrupted change, pause and resume passed.");return 0;}}
}
