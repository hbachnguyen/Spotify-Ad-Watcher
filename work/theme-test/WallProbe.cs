using System;using System.Drawing;using System.Windows.Forms;using System.Runtime.InteropServices;using System.Text;
class WallProbe{
delegate bool CB(IntPtr h,IntPtr p);
[DllImport("user32")]static extern bool EnumChildWindows(IntPtr h,CB cb,IntPtr p);
[DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string c,string t);
[DllImport("user32")]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
[DllImport("user32")]static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);
static void Main(){EnumChildWindows(FindWindow("Progman",null),delegate(IntPtr h,IntPtr p){var n=new StringBuilder(100);GetClassName(h,n,100);if(n.ToString().StartsWith("WPE")||n.ToString()=="WorkerW"){using(var b=new Bitmap(1500,950))using(var g=Graphics.FromImage(b)){var dc=g.GetHdc();bool ok=PrintWindow(h,dc,2);g.ReleaseHdc(dc);Console.WriteLine(n+" "+ok+" "+b.GetPixel(800,400)+" "+b.GetPixel(900,200));}}return true;},IntPtr.Zero);}
}
