using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class SlimScrollBar : Control
{
    int total,page,value,grab;
    bool dragging,hover;
    internal int SmallChange {get;set;}
    internal event EventHandler ValueChanged;
    internal SlimScrollBar(){
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
        Width=SystemInformation.VerticalScrollBarWidth;AccessibleRole=AccessibleRole.ScrollBar;AccessibleName="Scroll";TabStop=false;
    }
    int Limit {get{return Math.Max(0,total-page);}}
    internal int Value {get{return value;}set{
        int next=Math.Max(0,Math.Min(Limit,value));if(next==this.value)return;
        this.value=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
    }}
    internal void SetRange(int extent,int viewport){
        if(total==extent && page==viewport)return;total=extent;page=viewport;Value=value;Invalidate();
    }
    Rectangle Thumb {
        get {
            int width=Math.Max(3,Width/2),height=Math.Min(Height,Math.Max(width*3,(int)((long)Height*page/Math.Max(1,total))));
            int top=Limit==0?0:(int)Math.Round((double)value*(Height-height)/Limit);
            return new Rectangle(Width-width-1,top,width,height);
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var f=FindForm();if(f==null || WatcherWindow.ClearGlass(f,e.Graphics))return;e.Graphics.Clear(f.BackColor);
        if(f.BackgroundImage!=null){var p=f.PointToClient(PointToScreen(Point.Empty));e.Graphics.DrawImageUnscaled(f.BackgroundImage,-p.X,-p.Y);}
    }
    protected override void OnPaint(PaintEventArgs e){
        var r=Thumb;if(r.Height<r.Width || r.Width<1)return;
        var form=FindForm();bool dark=form!=null && form.BackColor.GetBrightness()<.5f;
        var color=Color.FromArgb(dragging?165:hover?136:98,dark?Color.LightGray:Color.DimGray);
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        RangeSelector.FillRound(e.Graphics,r.X,r.Y,r.Width,r.Height,r.Width/2f,color);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        var r=Thumb;if(e.Y<r.Top)Value-=page;else if(e.Y>=r.Bottom)Value+=page;
        else {grab=e.Y-r.Top;dragging=true;Capture=true;Invalidate();}
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(dragging)Value=(int)Math.Round((double)(e.Y-grab)*Limit/Math.Max(1,Height-Thumb.Height));
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=false;}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){dragging=false;Invalidate();}}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
}
internal class FixedViewport : Control
{
    readonly SlimScrollBar bar=new SlimScrollBar();
    int contentHeight, remainder;
    Bitmap backdrop;
    Image source;
    Point origin;
    Color baseColor;
    protected void ScrollToTop(){bar.Value=0;}
    protected int Offset { get { return bar.Value; } }
    protected int ViewWidth { get { return Width-(contentHeight>Height?bar.Width:0); } }
    internal FixedViewport(){
        SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
        bar.Dock=DockStyle.Right;bar.Visible=false;bar.SmallChange=24;Controls.Add(bar);
        bar.ValueChanged+=delegate{OffsetChanged();Invalidate();};
    }
    protected virtual void OffsetChanged(){}
    protected void ContentHeight(int height){
        contentHeight=Math.Max(0,height);
        bar.Value=Math.Min(bar.Value,Math.Max(0,height-Height));
        bar.SetRange(height,Height);
        bar.Visible=height>Height;bar.BringToFront();
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(bar!=null)ContentHeight(contentHeight);}
    protected override void OnMouseWheel(MouseEventArgs e){
        remainder+=e.Delta;int steps=remainder/120;remainder%=120;
        int lines=SystemInformation.MouseWheelScrollLines;
        int distance=lines<0?Height:lines*bar.SmallChange;
        bar.Value=Math.Max(0,Math.Min(Math.Max(0,contentHeight-Height),Offset-steps*distance));
        var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var form=FindForm();
        if(form==null || Width<1 || Height<1 || WatcherWindow.ClearGlass(form,e.Graphics))return;
        var at=form.PointToClient(PointToScreen(Point.Empty));
        if(backdrop==null || backdrop.Size!=ClientSize || origin!=at || source!=form.BackgroundImage || baseColor!=form.BackColor){
            if(backdrop!=null)backdrop.Dispose();
            backdrop=new Bitmap(Width,Height);origin=at;source=form.BackgroundImage;baseColor=form.BackColor;
            using(var g=Graphics.FromImage(backdrop)){g.Clear(baseColor);if(source!=null)g.DrawImageUnscaled(source,-at.X,-at.Y);}
        }
        e.Graphics.DrawImageUnscaled(backdrop,0,0);
    }
    protected override void Dispose(bool disposing){if(disposing && backdrop!=null)backdrop.Dispose();base.Dispose(disposing);}
}
internal sealed class FixedGallery : FixedViewport
{
    readonly System.Collections.Generic.List<Control> cards=new System.Collections.Generic.List<Control>();
    protected override CreateParams CreateParams { get { var cp=base.CreateParams;cp.ExStyle|=0x02000000;return cp; } }
    internal void ClearCards(){foreach(var c in cards.ToArray())c.Dispose();cards.Clear();ContentHeight(0);}
    internal void AddCard(Control c){cards.Add(c);Controls.Add(c);Arrange();}
    protected override void OffsetChanged(){Arrange();}
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Arrange();}
    void Arrange(){
        if(cards==null || cards.Count==0)return;
        var first=cards[0];int w=first.Width+first.Margin.Horizontal,h=first.Height+first.Margin.Vertical;
        int columns=Math.Max(1,Width/w);
        if(((cards.Count+columns-1)/columns)*h>Height)columns=Math.Max(1,(Width-SystemInformation.VerticalScrollBarWidth)/w);
        ContentHeight(((cards.Count+columns-1)/columns)*h);
        for(int i=0;i<cards.Count;i++)cards[i].Location=new Point(i%columns*w+first.Margin.Left,i/columns*h+first.Margin.Top-Offset);
    }
}
internal sealed class RestartLog : FixedViewport
{
    const TextFormatFlags Flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    int textHeight;
    protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Measure();}
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Measure();}
    void Measure(){
        if(Width<1)return;
        textHeight=TextRenderer.MeasureText(Text,Font,new Size(Width,int.MaxValue),Flags).Height;
        if(textHeight>Height)textHeight=TextRenderer.MeasureText(Text,Font,new Size(Math.Max(1,Width-SystemInformation.VerticalScrollBarWidth),int.MaxValue),Flags).Height;
        ContentHeight(textHeight);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(0,-Offset,ViewWidth,Math.Max(Height,textHeight)),ForeColor,Flags);
    }
}
