using System;using System.Drawing;using System.Windows.Forms;using System.Runtime.InteropServices;
class DcTest{
[DllImport("user32")]static extern IntPtr GetWindowDC(IntPtr hwnd);
[DllImport("user32")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
[DllImport("gdi32")]static extern bool BitBlt(IntPtr d,int x,int y,int w,int h,IntPtr s,int sx,int sy,int rop);
[DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out Rectangle r);
static void Main(){foreach(var process in System.Diagnostics.Process.GetProcesses()){IntPtr h=process.MainWindowHandle;if(h==IntPtr.Zero)continue;Rectangle r;GetWindowRect(h,out r);int w=r.Width-r.X,ht=r.Height-r.Y;if(w<200||ht<200||w>5000||ht>4000)continue;
using(var b=new Bitmap(w,ht))using(var g=Graphics.FromImage(b)){var dc=GetWindowDC(h);var dest=g.GetHdc();bool ok=BitBlt(dest,0,0,w,ht,dc,0,0,0xcc0020);g.ReleaseHdc(dest);ReleaseDC(h,dc);var unique=new System.Collections.Generic.HashSet<int>();for(int y=20;y<ht-20;y+=17)for(int x=20;x<w-20;x+=17)unique.Add(b.GetPixel(x,y).ToArgb());Console.WriteLine(process.ProcessName+" "+ok+" unique="+unique.Count);}}}}