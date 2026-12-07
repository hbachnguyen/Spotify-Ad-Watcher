using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class Fixture : Form
{
    static void Main() { Application.Run(new Fixture()); }
    Fixture() { Opacity = 0; Text = "Advertisement"; }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        File.AppendAllText("fixture-starts.txt", Process.GetCurrentProcess().Id + Environment.NewLine);
    }
}
