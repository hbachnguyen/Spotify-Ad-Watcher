using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal sealed class AlbumCover : Control
{
    readonly Timer timer = new Timer { Interval = 32 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    Image artwork, outgoing;
    bool vinyl, playing, overview = true;
    double changeTime = -1000, scaleTime = -1000, morphTime = -1000, lastTick;
    float fromScale = 1, toScale = 1, fromMorph, angle;

    const double RevolutionMilliseconds=5600;
    internal int ArtworkExtent {get;private set;}
    internal event Action ModeChanged;
    internal int SleeveSize {get{return (int)Math.Round(Math.Min(Width,Height)*70.0/104);}}
    internal AlbumCover()
    {
        DoubleBuffered = true;
        AccessibleName = "Show vinyl record";
        AccessibleRole = AccessibleRole.PushButton;
        Cursor = Cursors.Hand;
        TabStop = true;
        Visible = false;
        timer.Tick += delegate {
            double now = clock.Elapsed.TotalMilliseconds;
            if(playing && vinyl){
                double dt=Math.Min(200,now-lastTick);
                angle=(angle+(float)(dt*360/RevolutionMilliseconds))%360;
            }
            lastTick = now;
            UpdateHitArea();
            if (Progress(changeTime)==1 && outgoing!=null) { outgoing.Dispose(); outgoing=null; }
            Invalidate();
            SyncTimer();
        };
        VisibleChanged += delegate { SyncTimer(); };
    }

    float Progress(double start){
        double t = Math.Min(1,(clock.Elapsed.TotalMilliseconds-start)/220);
        return (float)(t*t*(3-2*t));
    }
    float Morph { get { return fromMorph+((vinyl?1:0)-fromMorph)*Progress(morphTime); } }
    float ScaleNow { get { return fromScale+(toScale-fromScale)*Progress(scaleTime); } }

    internal void SyncTimer(){
        var form=FindForm();
        bool active=Visible && overview && artwork!=null && form!=null && form.WindowState!=FormWindowState.Minimized;
        bool animate=playing && vinyl || Progress(morphTime)<1 || Progress(changeTime)<1 || Progress(scaleTime)<1;
        if(active && animate){
            if(!timer.Enabled)lastTick=clock.Elapsed.TotalMilliseconds;
            timer.Start();
        }else timer.Stop();
    }
    void UpdateHitArea(){
        int extent=(int)Math.Round(SleeveSize+(Math.Min(Width,Height)-SleeveSize)*Morph);
        if(extent==ArtworkExtent)return;
        ArtworkExtent=extent;
        var old=Region;
        Region=new Region(new Rectangle(0,Height-extent,extent,extent));
        if(old!=null)old.Dispose();
        if(ModeChanged!=null)ModeChanged();
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(clock!=null)UpdateHitArea();}
    internal void SetOverview(bool value){overview=value;SyncTimer();}
    protected override void OnClick(EventArgs e){
        base.OnClick(e);
        if(artwork==null)return;
        fromMorph=Morph;vinyl=!vinyl;morphTime=clock.Elapsed.TotalMilliseconds;
        AccessibleName=vinyl?"Show album cover":"Show vinyl record";
        UpdateHitArea();
        SyncTimer();Invalidate();
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode==Keys.Return || e.KeyCode==Keys.Space){e.SuppressKeyPress=true;OnClick(EventArgs.Empty);}
        else base.OnKeyDown(e);
    }
    internal void SetMotion(Motion motion){
        playing=motion==Motion.Play;
        float target=motion==Motion.Hold?.94f:1f;
        if(target!=toScale){fromScale=ScaleNow;toScale=target;scaleTime=clock.Elapsed.TotalMilliseconds;}
        SyncTimer();
    }
    internal void Replace(Image next){
        if(outgoing!=null)outgoing.Dispose();
        outgoing=artwork;artwork=next;
        if(next==null && outgoing!=null){outgoing.Dispose();outgoing=null;}
        Visible=next!=null;
        changeTime=clock.Elapsed.TotalMilliseconds;
        SyncTimer();Invalidate();
    }
    static void DrawCover(Graphics g,Image image,float side,float opacity){
        if(image==null || opacity<=0)return;
        int size=Math.Max(1,(int)Math.Round(side));
        using(var attrs=new ImageAttributes()){
            attrs.SetWrapMode(WrapMode.TileFlipXY);
            attrs.SetColorMatrix(new ColorMatrix{Matrix33=opacity});
            g.DrawImage(image,new Rectangle(-size/2,-size/2,size,size),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attrs);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        WatcherWindow.PaintSurface(this,g);
        if(artwork==null)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        float morph=Morph, blend=Progress(changeTime);
        int extent=Math.Max(1,ArtworkExtent);
        float size=extent*ScaleNow*(.97f+.03f*blend);
        var state=g.Save();
        g.TranslateTransform(extent/2f,Height-extent/2f);
        if(morph<1){
            DrawCover(g,outgoing,size,1-morph);DrawCover(g,artwork,size,(1-morph)*blend);
        }
        if(morph>=1)DrawRecord(g,size,blend);
        else if(morph>0){
            // Fade the whole platter in together, including grooves, label and arm.
            using(var layer=new Bitmap(extent,extent)){
                using(var record=Graphics.FromImage(layer)){
                    record.SmoothingMode=SmoothingMode.AntiAlias;
                    record.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    record.TranslateTransform(extent/2f,extent/2f);
                    DrawRecord(record,size,blend);
                }
                DrawCover(g,layer,extent,morph);
            }
        }
        g.Restore(state);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
    void DrawRecord(Graphics g,float size,float blend){
        float radius=size*.484f;
            var disc=new RectangleF(-radius,-radius,2*radius,2*radius);
            using(var sheen=new LinearGradientBrush(disc,Color.Black,Color.Black,38f)){
                sheen.InterpolationColors=new ColorBlend{
                    Positions=new[]{0f,.22f,.37f,.54f,.75f,1f},
                    Colors=new[]{Color.FromArgb(16,17,20),Color.FromArgb(31,32,35),Color.FromArgb(61,62,65),Color.FromArgb(20,20,22),Color.FromArgb(43,44,47),Color.FromArgb(14,14,17)}};
                g.FillEllipse(sheen,disc);
            }
            using(var groove=new Pen(Color.FromArgb(42,175,177,182),Math.Max(.6f,size*.008f))){
                for(float r=.54f;r<1;r+=.085f)g.DrawEllipse(groove,-radius*r,-radius*r,2*radius*r,2*radius*r);
            }
        var state=g.Save();
        float side=size*.49f;
        using(var clip=new GraphicsPath()){
            clip.AddEllipse(-side/2,-side/2,side,side);g.SetClip(clip,CombineMode.Intersect);
        }
        g.RotateTransform(angle);
        DrawCover(g,outgoing,side,1);DrawCover(g,artwork,side,blend);
        g.Restore(state);
            using(var metal=new SolidBrush(Color.FromArgb(195,196,199)))
            using(var arm=new Pen(metal,Math.Max(1,size*.022f))){
                arm.StartCap=arm.EndCap=LineCap.Round;
                g.FillEllipse(metal,-size*.018f,-size*.018f,size*.036f,size*.036f);
                g.DrawLines(arm,new[]{new PointF(size*.43f,-size*.40f),new PointF(size*.38f,-size*.13f),new PointF(size*.30f,-size*.055f)});
                g.FillEllipse(metal,size*.395f,-size*.435f,size*.07f,size*.07f);
            }
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();if(artwork!=null)artwork.Dispose();if(outgoing!=null)outgoing.Dispose();}
        base.Dispose(disposing);
    }
}
