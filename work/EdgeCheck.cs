using System;using System.Drawing;using System.Linq;using System.Windows.Forms;using System.Runtime.InteropServices;
class EdgeCheck{
delegate bool Callback(IntPtr h,IntPtr p);
[DllImport("user32.dll")]static extern bool EnumThreadWindows(uint id,Callback cb,IntPtr p);
[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
[STAThread]static void Main(){using(var f=new WatcherWindow()){f.BindHistory(new History());f.Show();Application.DoEvents();f.Controls.OfType<Button>().First(b=>b.AccessibleName=="Menu").PerformClick();Application.DoEvents();bool ok=false;EnumThreadWindows(GetCurrentThreadId(),delegate(IntPtr h,IntPtr p){var m=Control.FromHandle(h) as ContextMenuStrip;if(m==null||!m.Visible)return true;var r=m.Items[0].Bounds;using(var img=new Bitmap(m.Width,m.Height)){m.DrawToBitmap(img,m.ClientRectangle);int y=r.Top+r.Height/2;ok=r.Left==0&&r.Right==m.ClientSize.Width&&img.GetPixel(2,y)==img.GetPixel(m.Width-1,y)&&img.GetPixel(2,y)!=img.GetPixel(2,2)&&m.Region==null;Console.WriteLine("Row "+r+" popup "+m.ClientSize+" edge match "+ok);}return true;},IntPtr.Zero);if(!ok)Environment.Exit(1);}}
}
