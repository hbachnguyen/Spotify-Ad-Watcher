using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
class Test {
 static void Pump(){for(int i=0;i<20;i++){Application.DoEvents();Thread.Sleep(30);}}
 static Color Read(Point p){using(var b=new Bitmap(1,1)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(p,Point.Empty,b.Size);return b.GetPixel(0,0);}}
 [STAThread] static void Main(){var back=new Form{StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(200,200,330,300),BackColor=Color.Red};back.Show();var key=Color.FromArgb(14,15,17);var main=new Form{StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(240,240,200,150),BackColor=key,TransparencyKey=key};main.Show();var surfaces=new GlassSurfaces(main);var p=main.PointToScreen(new Point(60,60));Console.WriteLine("live "+surfaces.Update(true));Pump();Console.WriteLine(Read(p));back.BackColor=Color.Blue;Pump();Console.WriteLine(Read(p));Console.WriteLine("wall "+surfaces.Update(false));Pump();Console.WriteLine(Read(p));surfaces.Dispose();main.Close();back.Close();}
}
