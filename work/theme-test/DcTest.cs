using System;using System.Drawing;using System.Windows.Forms;using System.Runtime.InteropServices;
class DcTest{
[DllImport("user32")]static extern IntPtr GetWindowDC(IntPtr hwnd);
[DllImport("user32")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
[DllImport("gdi32")]static extern bool BitBlt(IntPtr d,int x,int y,int w,int h,IntPtr s,int sx,int sy,int rop);
[STAThread] static void Main(){using(var back=new Form{BackColor=Color.Blue,Bounds=new Rectangle(200,200,250,250),StartPosition=FormStartPosition.Manual,TopMost=true})
using(var cover=new Form{BackColor=Color.Lime,Bounds=new Rectangle(200,200,250,250),StartPosition=FormStartPosition.Manual,TopMost=true}){back.Show();cover.Show();for(int i=0;i<12;i++){Application.DoEvents();System.Threading.Thread.Sleep(25);}using(var b=new Bitmap(1,1))using(var g=Graphics.FromImage(b)){var dc=GetWindowDC(back.Handle);var dest=g.GetHdc();Console.WriteLine(BitBlt(dest,0,0,1,1,dc,100,100,0xcc0020));g.ReleaseHdc(dest);ReleaseDC(back.Handle,dc);Console.WriteLine(b.GetPixel(0,0));}}}}
