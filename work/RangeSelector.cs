using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class RangeSelector : Panel
{
    sealed class Segment : RadioButton
    {
        readonly RangeSelector selector;
        internal Segment(RangeSelector owner, string text)
        {
            selector = owner;
            Text = text;
            AccessibleName = text;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            selector.PaintTrack(e.Graphics, Left);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -3));
        }
    }

    readonly Segment today, all;
    readonly Timer frames = new Timer { Interval = 15 };
    readonly Stopwatch elapsed = new Stopwatch();
    float from, position, target;
    internal bool Today { get { return today.Checked; } }
    internal event EventHandler Changed;

    internal RangeSelector()
    {
        DoubleBuffered = true;
        today = new Segment(this, "Today");
        all = new Segment(this, "All time");
        Controls.AddRange(new Control[] { today, all });
        today.Checked = true;
        today.CheckedChanged += SelectionChanged;
        all.CheckedChanged += SelectionChanged;
        frames.Tick += delegate {
            float t = Math.Min(1f, elapsed.ElapsedMilliseconds / 160f);
            position = from + (target - from) * t * t * (3 - 2 * t);
            Invalidate(true);
            if (t == 1f) frames.Stop();
        };
    }

    void SelectionChanged(object sender, EventArgs e)
    {
        if (!((RadioButton)sender).Checked) return;
        from = position;
        target = sender == today ? 0 : 1;
        elapsed.Restart();
        frames.Start();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (all == null) return;
        int split = Width / 2;
        today.Bounds = new Rectangle(0, 0, split, Height);
        all.Bounds = new Rectangle(split, 0, Width - split, Height);
    }

    void PaintTrack(Graphics g, int offset)
    {
        var state = g.Save();
        g.TranslateTransform(-offset, 0);
        WatcherWindow.PaintSurface(this, g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float pad = Height * .07f;
        FillRound(g, 0, 0, Width, Height, Height * .23f, ControlPaint.Light(BackColor, .06f));
        FillRound(g, pad + position * today.Width, pad, today.Width - 2 * pad,
            Height - 2 * pad, Height * .18f, Color.FromArgb(46, ForeColor));
        g.Restore(state);
    }

    internal static void FillRound(Graphics g, float x, float y, float w, float h, float radius, Color color)
    {
        float d = 2 * radius;
        using (var path = new GraphicsPath())
        using (var brush = new SolidBrush(color)) {
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);
            path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
            g.FillPath(brush,path);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) frames.Dispose();
        base.Dispose(disposing);
    }
}
