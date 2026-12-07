using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;
class ActualGlass{
 static IEnumerable<Control> Tree(Control f){return f.Controls.Cast<Control>().SelectMany(x=>new[]{x}.Concat(Tree(x)));}
 static void Pump(){for(int i=0;i<30;i++){Application.DoEvents();Thread.Sleep(30);}}
 static void Sample(Control c){var pt=c.PointToScreen(new Point(14,15));using(var b=new Bitmap(1,1))using(var g=Graphics.FromImage(b)){g.CopyFromScreen(pt,Point.Empty,b.Size);Console.Write(pt+" "+b.GetPixel(0,0)+" ");}using(var shot=new Bitmap(400,400))using(var g=Graphics.FromImage(shot)){g.CopyFromScreen(pt,Point.Empty,shot.Size);shot.Save("theme-test/actual.png");}}
 [STAThread] static void Main(){var back=new Form{BackColor=Color.Red,WindowState=FormWindowState.Maximized};back.TopMost=true;back.Show();var f=new WatcherWindow();f.BindHistory(new History());f.Show();var tile=Tree(f).OfType<Button>().First(x=>x.Text=="Frosted Glass");tile.Parent.Show();tile.Parent.BringToFront();tile.PerformClick();var mode=typeof(WatcherWindow).GetField("liveGlass",BindingFlags.NonPublic|BindingFlags.Instance);var apply=typeof(WatcherWindow).GetMethod("ApplyAppearance",BindingFlags.NonPublic|BindingFlags.Instance);foreach(var live in new[]{true,false}){mode.SetValue(f,live);apply.Invoke(f,null);if(f.Owner!=null){if(f.Owner.Owner!=null)f.Owner.Owner.TopMost=true;f.Owner.TopMost=true;}f.TopMost=true;f.Activate();back.BackColor=Color.Red;Pump();Console.Write("live="+live+" key="+f.TransparencyKey+" ");Sample(tile.Parent);back.BackColor=Color.Blue;
 if(live){var clock=System.Diagnostics.Stopwatch.StartNew();int grey=0;bool updated=false;
 var point=tile.Parent.PointToScreen(new Point(14,15));
 using(var pixel=new Bitmap(1,1))using(var g=Graphics.FromImage(pixel)){
 while(clock.ElapsedMilliseconds<1500){Application.DoEvents();g.CopyFromScreen(point,Point.Empty,pixel.Size);var color=pixel.GetPixel(0,0);
 if(color.B>color.R+80){updated=true;break;}if(color.R<color.B+80)grey++;Thread.Sleep(3);}}
 Console.Write("transition="+clock.ElapsedMilliseconds+"ms greySamples="+grey+" ");if(!updated)throw new Exception("No blue frame");}
 Pump();Sample(tile.Parent);Console.WriteLine();}f.Close();back.Close();}
}
