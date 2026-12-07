using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal sealed class AlbumCover : Control
{
    readonly Timer timer = new Timer { Interval = 16 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    Image artwork;
    Bitmap outgoing;
    double changeTime = -1000, scaleTime = -1000;
    float fromScale = 1, toScale = 1;

    internal AlbumCover()
    {
        DoubleBuffered = true;
        AccessibleName = "Album cover";
        Visible = false;
        timer.Tick += delegate {
            Invalidate();
            if (Progress(changeTime) == 1 && Progress(scaleTime) == 1) Finish();
        };
        VisibleChanged += delegate { if (!Visible) Finish(); };
    }

    float Progress(double start)
    {
        double t = Math.Min(1, (clock.Elapsed.TotalMilliseconds - start) / 220);
        return (float)(t * t * (3 - 2 * t));
    }

    float ScaleNow { get { return fromScale + (toScale - fromScale) * Progress(scaleTime); } }

    internal void SetPaused(bool paused)
    {
        float target = paused ? .94f : 1f;
        if (target == toScale) return;
        fromScale = ScaleNow;
        toScale = target;
        scaleTime = clock.Elapsed.TotalMilliseconds;
        if (Visible) timer.Start();
    }

    internal void Replace(Image next)
    {
        Bitmap prior = null;
        if (Visible && artwork != null && next != null) {
            prior = new Bitmap(Width, Height);
            using (var g = Graphics.FromImage(prior)) PaintArtwork(g);
        }
        Finish();
        if (artwork != null) artwork.Dispose();
        artwork = next;
        outgoing = prior;
        Visible = next != null;
        changeTime = clock.Elapsed.TotalMilliseconds;
        if (Visible) timer.Start();
        Invalidate();
    }

    void Finish()
    {
        timer.Stop();
        if (outgoing != null) { outgoing.Dispose(); outgoing = null; }
    }

    protected override void OnPaint(PaintEventArgs e) { PaintArtwork(e.Graphics); }

    void PaintArtwork(Graphics g)
    {
        g.Clear(Color.White);
        if (artwork == null) return;
        if (outgoing != null) g.DrawImageUnscaled(outgoing, 0, 0);
        float blend = Progress(changeTime);
        float scale = ScaleNow * (.97f + .03f * blend);
        int size = Math.Max(1, (int)Math.Round(Math.Min(Width, Height) * scale));
        var bounds = new Rectangle((Width-size)/2, (Height-size)/2, size, size);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var attributes = new ImageAttributes()) {
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = blend });
            g.DrawImage(artwork, bounds, 0, 0, artwork.Width, artwork.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Finish(); timer.Dispose(); if (artwork != null) artwork.Dispose(); }
        base.Dispose(disposing);
    }
}
