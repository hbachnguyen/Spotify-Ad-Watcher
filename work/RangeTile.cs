using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class RangeTile : RadioButton
{
    readonly Timer animation = new Timer { Interval = 15 };
    readonly Stopwatch elapsed = new Stopwatch();
    float start, amount;

    internal RangeTile()
    {
        Appearance = Appearance.Button;
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint, true);
        animation.Tick += delegate {
            float t = Math.Min(1f, elapsed.ElapsedMilliseconds / 160f);
            amount = start + ((Checked ? 1f : 0f) - start) * t * t * (3 - 2 * t);
            Invalidate();
            if (t == 1f) animation.Stop();
        };
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (IsHandleCreated && Visible) {
            start = amount;
            elapsed.Restart();
            animation.Start();
        } else amount = Checked ? 1 : 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float d = Height * .32f;
        float w = Width - 2, h = Height - 2;
        using (var shape = new GraphicsPath()) {
            shape.AddArc(1,1,d,d,180,90);
            shape.AddArc(1+w-d,1,d,d,270,90);
            shape.AddArc(1+w-d,1+h-d,d,d,0,90);
            shape.AddArc(1,1+h-d,d,d,90,90);
            shape.CloseFigure();
            using (var baseFill = new SolidBrush(Color.FromArgb(249,248,247)))
                e.Graphics.FillPath(baseFill, shape);
            using (var tint = new SolidBrush(Color.FromArgb((int)(255 * amount), 244,227,218)))
                e.Graphics.FillPath(tint, shape);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(ForeColor)) e.Graphics.DrawPath(pen, shape);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
