using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class WatcherWindow : Form
{
    readonly Label heading = new Label();
    readonly Label detail = new Label();
    readonly Label artist = new Label();
    readonly AlbumCover cover = new AlbumCover();
    internal readonly Button Toggle = new RoundedButton();
    sealed class RoundedButton : Button
    {
        internal RoundedButton() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintSurface(this,e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = BackColor;
            if (Enabled && ClientRectangle.Contains(PointToClient(MousePosition)))
                fill = ControlPaint.Dark(fill, Capture ? .12f : .04f);
            RangeSelector.FillRound(e.Graphics, 0, 0, Width, Height, Height * .18f, fill);
            var watcher=FindForm() as WatcherWindow;
            if(watcher!=null && watcher.acrylicActive){
                // Preserve the button alpha under the glyphs.
                using(var ink=new SolidBrush(Enabled?ForeColor:SystemColors.GrayText))
                using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                    e.Graphics.DrawString(Text,Font,ink,ClientRectangle,format);
            }else TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -6, -5), ForeColor, fill);
        }
    }
    sealed class WindowDot : Button {
        readonly Color fill;
        readonly string symbol;
        internal WindowDot(string label,string symbol,Color fill,int x){
            this.fill=fill;this.symbol=symbol;AccessibleName=label;Cursor=Cursors.Hand;
            Bounds=new Rectangle(x,8,20,24);DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;PaintSurface(this,g);g.SmoothingMode=SmoothingMode.AntiAlias;
            float d=Width*.60f;
            var circle=new RectangleF((Width-d)/2,(Height-d)/2,d,d);
            using(var brush=new SolidBrush(fill))g.FillEllipse(brush,circle);
            using(var rim=new Pen(Color.FromArgb(45,0,0,0)))g.DrawEllipse(rim,circle);
            if(ClientRectangle.Contains(PointToClient(MousePosition)) || Focused && ShowFocusCues){
                float cx=circle.Left+d/2, cy=circle.Top+d/2, r=d*.21f;
                using(var pen=new Pen(Color.FromArgb(80,45,30),d*.10f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    if(symbol=="×"){
                        g.DrawLine(pen,cx-r,cy-r,cx+r,cy+r);
                        g.DrawLine(pen,cx-r,cy+r,cx+r,cy-r);
                    }else if(symbol=="−"){
                        g.DrawLine(pen,cx-r,cy,cx+r,cy);
                    }else{
                        g.DrawLine(pen,cx,cy-r,cx,cy+r);
                        g.DrawLines(pen,new[]{new PointF(cx-r,cy),new PointF(cx,cy+r),new PointF(cx+r,cy)});
                    }
                }
            }
        }
    }
    internal event EventHandler QuitRequested;
    Color clay = Color.FromArgb(155, 76, 53);
    sealed class LogoPanel : Panel
    {
        internal LogoPanel() { DoubleBuffered = true; }
    }
    readonly Panel mark = new LogoPanel();
    readonly Timer animation = new Timer { Interval = 30 };
    readonly SpotifyMeter meter=new SpotifyMeter();
    readonly float[] levels=new float[5];
    readonly BeatEnvelope beat=new BeatEnvelope();
    Motion motion;
    readonly Label[] values = { new Label(), new Label(), new Label() };
    readonly Label lastBreak = new Label();
    readonly RangeSelector ranges = new RangeSelector();
    internal event EventHandler RangeChanged;

    internal WatcherWindow()
    {
        DoubleBuffered=true;
        SuspendLayout();
        Text = "Spotify Ad Watcher";
        BackColor = Color.White;
        ForeColor = Color.FromArgb(48, 44, 40);
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        Resize+=delegate{cover.SyncTimer();};
        Icon = new Icon(typeof(WatcherWindow), "Watcher.ico");
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 660);

        mark.Bounds = new Rectangle(52, 42, 25, 24);
        int[] heights = { 5, 13, 20, 10, 4 };
        mark.Paint += delegate(object sender, PaintEventArgs e) {
            e.Graphics.ScaleTransform(mark.ClientSize.Width / 25f, mark.ClientSize.Height / 24f);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(clay, 3)) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                for (int i = 0; i < heights.Length; i++) {
                    float height = heights[i]*levels[i];
                    if(height<.2f){
                        using(var brush=new SolidBrush(clay))e.Graphics.FillEllipse(brush,.5f+i*5,10.5f,3,3);
                        continue;
                    }
                    e.Graphics.DrawLine(pen, 2 + i * 5, 12 - height / 2f, 2 + i * 5, 12 + height / 2f);
                }
            }
        };
        var brand = new Label { Font = new Font(Font,FontStyle.Bold), Text = "Spotify Ad Watcher", AutoSize = true, Location = new Point(85, 43) };
        heading.Bounds = new Rectangle(48, 159, 545, 62);
        heading.Font = new Font("Georgia", 32f);
        animation.Tick += delegate {
            float peak=meter.Peak();
            float target=beat.Sample(peak);
            for(int i=0;i<levels.Length;i++) levels[i]+=(target-levels[i])*(target>levels[i]? 1f-.055f*Math.Abs(i-2) : .14f+.018f*i);
            mark.Invalidate();
        };
        VisibleChanged += delegate { animation.Enabled = Visible && motion == Motion.Play; };
        detail.Font = new Font("Segoe UI", 13f);
        detail.Bounds = new Rectangle(32, 149, 435, 30);
        cover.Bounds = new Rectangle(52, 202, 104, 104);
        cover.ModeChanged+=LayoutTrack;
        artist.ForeColor = Color.FromArgb(100, 94, 88);
        artist.Font = new Font("Segoe UI", 9f);
        artist.AutoEllipsis = true;
        artist.UseMnemonic = false;
        artist.TextAlign = ContentAlignment.MiddleLeft;
        artist.Visible = false;
        detail.TextAlign = ContentAlignment.MiddleLeft;
        detail.ForeColor = Color.FromArgb(100, 94, 88);
        detail.AutoEllipsis = true;
        detail.UseMnemonic = false;
        var rule = new Panel { Bounds = new Rectangle(52, 335, 536, 1), BackColor = Color.FromArgb(231, 227, 222) };
        var section = new Label { Font = new Font(Font,FontStyle.Bold), Text = "Statistics", AutoSize = true, Location = new Point(52, 363) };
        ranges.Bounds = new Rectangle(438, 354, 150, 32);
        ranges.Changed += delegate { if (RangeChanged != null) RangeChanged(this, EventArgs.Empty); };
        string[] labels = { "Ad breaks detected", "Successful restarts", "Median restart time" };
        for (int i = 0; i < 3; i++) {
            int x = 52 + 180 * i;
            values[i].Bounds = new Rectangle(x, 410, 170, 40);
            values[i].Font = new Font("Georgia", 19f);
            var caption = new Label { Text = labels[i], Bounds = new Rectangle(x, 456, 170, 24),
                Font = new Font("Segoe UI", 9f), ForeColor = detail.ForeColor };
            Controls.Add(values[i]);
            Controls.Add(caption);
        }
        lastBreak.Bounds = new Rectangle(52, 502, 536, 32);
        lastBreak.AutoEllipsis = true;
        lastBreak.Font = new Font("Segoe UI", 9f);
        lastBreak.ForeColor = detail.ForeColor;
        var bottomRule = new Panel { Bounds = new Rectangle(52, 557, 536, 1), BackColor = rule.BackColor };
        Toggle.Bounds = new Rectangle(52, 581, 148, 38);
        Toggle.FlatStyle = FlatStyle.Flat;
        Toggle.FlatAppearance.BorderSize = 0;
        Toggle.BackColor = clay;
        Toggle.ForeColor = Color.White;
        var close=new WindowDot("Quit watcher","×",Color.FromArgb(255,95,87),10);
        var minimize=new WindowDot("Minimize","−",Color.FromArgb(255,189,46),30);
        var tray=new WindowDot("Hide to tray","↓",Color.FromArgb(40,200,64),50);
        close.Click+=delegate{if(QuitRequested!=null)QuitRequested(this,EventArgs.Empty);};
        minimize.Click+=delegate{WindowState=FormWindowState.Minimized;};
        tray.Click+=delegate{Hide();};
        Controls.AddRange(new Control[] { mark, brand, heading, cover, artist, detail, rule, section, ranges, lastBreak, bottomRule, Toggle, songHeart, close, minimize, tray });
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        };
        ResumeLayout(true);
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        const int windowCornerPreference = 33;
        int roundSmall = 3;
        DwmSetWindowAttribute(Handle, windowCornerPreference, ref roundSmall, sizeof(int));
        if(Glass)QueueGlassUpdate();
    }

    internal void Animate(Motion next)
    {
        if (motion == next) return;
        motion = next;
        cover.SetMotion(next);
        animation.Enabled = motion == Motion.Play && Visible;
        if (motion != Motion.Play) {
            beat.Reset();
            Array.Clear(levels,0,levels.Length);

            mark.Invalidate();
        }
    }

    protected override void WndProc(ref Message message)
    {
        const int wmSysCommand = 0x0112, scMove = 0xF010;
        if (message.Msg == wmSysCommand && (message.WParam.ToInt64() & 0xFFF0) == scMove) return;
        base.WndProc(ref message);
        // Wallpaper changes, display reconfiguration and DPI transitions.
        if(WallpaperMode && (message.Msg==0x1A || message.Msg==0x7E || message.Msg==0x2E0)){
            ScheduleWallpaper();
            return;
        }
        // WM_SETTINGCHANGE, WM_DWMCOMPOSITIONCHANGED, WM_POWERBROADCAST.
        if(message.Msg==0x1A || message.Msg==0x31E || message.Msg==0x218)QueueGlassUpdate();
    }

    Statistics displayedStats; BreakRecord currentRestart; Action refreshRestarts;
    internal void ShowStats(Statistics stats, BreakRecord pending)
    {
        displayedStats=stats; currentRestart=pending; if(refreshRestarts!=null)refreshRestarts();
        var rows = stats.Range(ranges.Today, DateTime.Today);
        var times = rows.Where(r => r.RestartMilliseconds.HasValue).Select(r => r.RestartMilliseconds.Value).ToArray();
        double? median = Statistics.MedianSeconds(times);
        values[0].Text = rows.Length.ToString("N0");
        values[1].Text = times.Length.ToString("N0");
        values[2].Text = median.HasValue ? median.Value.ToString("0.0") + " s" : "—";
        var last = rows.LastOrDefault();
        string summary = ranges.Today ? "No breaks detected today." : "No breaks detected yet.";
        if (last != null) {
            var local = last.ConfirmedUtc.ToLocalTime();
            string when = local.Date == DateTime.Today ? local.ToShortTimeString() : local.ToString("g");
            string outcome = last.RestartMilliseconds.HasValue ? "Reopened in " + (last.RestartMilliseconds.Value / 1000.0).ToString("0.0") + " s" :
                (last == pending ? "Restarting…" : "Return unconfirmed");
            summary = "Last break " + when + "  ·  " + outcome;
        }
        lastBreak.Text = stats.StorageNotice ?? summary;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { animation.Dispose(); meter.Dispose(); }
        base.Dispose(disposing);
    }

    internal static void DrawHeart(Graphics g,Rectangle box,Color ink,bool filled){
        var state=g.Save();
        float size=Math.Min(box.Width,box.Height)*.49f;
        g.TranslateTransform(box.X+(box.Width-size)/2,box.Y+(box.Height-size)/2);
        g.ScaleTransform(size/20,size/20);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=new GraphicsPath()){
            path.AddBezier(10,17,8,15,1,10,1,6);
            path.AddBezier(1,6,1,1,7,0,10,5);
            path.AddBezier(10,5,13,0,19,1,19,6);
            path.AddBezier(19,6,19,10,12,15,10,17);
            path.CloseFigure();
            if(filled)using(var brush=new SolidBrush(ink))g.FillPath(brush,path);
            using(var pen=new Pen(ink,1.6f))g.DrawPath(pen,path);
        }
        g.Restore(state);
    }
    sealed class HeartButton : Button {
        internal bool Filled;
        internal HeartButton(){Cursor=Cursors.Hand;DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){
            PaintSurface(this,e.Graphics);DrawHeart(e.Graphics,ClientRectangle,ForeColor,Filled);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
        }
    }
    readonly HeartButton songHeart=new HeartButton{Visible=false};
    History songHistory;
    string currentSong;
    void UpdateSongHeart(){
        songHeart.Visible=currentSong!=null;
        songHeart.Filled=songHistory!=null && songHistory.IsFavorite(currentSong);
        songHeart.AccessibleName=songHeart.Filled?"Unheart this song":"Heart this song";
        songHeart.Invalidate();
    }    bool hasCover;
    string measuredTitle;
    Size measuredSize;
    int bottomPadding;
    void LayoutTrack()
    {
        int artBottom=cover.Bottom;
        int extent=hasCover?cover.ArtworkExtent:cover.SleeveSize;
        heading.Top=artBottom-extent-heading.Height-(int)Math.Round(cover.SleeveSize*15.0/70);
        int left = hasCover ? cover.Left+extent+cover.SleeveSize/5 : cover.Left;
        int right=ClientSize.Width-cover.Left;
        int buttonSize=cover.SleeveSize/2;
        songHeart.SetBounds(right-buttonSize,artBottom-buttonSize,buttonSize,buttonSize);
        // Reserve the expanded footprint so text stays on the same baseline during the slide.
        int reserved=hasCover?cover.Width-extent:0;
        int width = Math.Max(1,right-left-reserved-(currentSong==null?0:buttonSize));
        int line = cover.SleeveSize * 2 / 5;
        int middle = artBottom-cover.SleeveSize/2;
        if (hasCover && artist.Text.Length > 0) {
            detail.TextAlign = ContentAlignment.BottomLeft;
            var size = new Size(width, line);
            if (measuredTitle != detail.Text || measuredSize != size) {
                measuredTitle = detail.Text;
                measuredSize = size;
                using (var sample = new Bitmap(width, line))
                using (var screen = detail.CreateGraphics()) {
                    sample.SetResolution(screen.DpiX, screen.DpiY);
                    using (var g = Graphics.FromImage(sample)) {
                        g.Clear(Color.White);
                        TextRenderer.DrawText(g, detail.Text, detail.Font, new Rectangle(Point.Empty,size),
                            Color.Black, TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
                    }
                    bottomPadding = 0;
                    for (int y = line-1; y >= 0; y--) {
                        bool ink = false;
                        for (int x = 0; x < width && !ink; x++) ink = sample.GetPixel(x,y).R < 180;
                        if (ink) { bottomPadding = line-1-y; break; }
                    }
                }
            }
            int top = artBottom - line + bottomPadding;
            artist.SetBounds(left, top-line, width, line);
            detail.SetBounds(left, top, width, line);
            return;
        }
        detail.TextAlign = ContentAlignment.MiddleLeft;
        artist.SetBounds(left, middle - line, width, line);
        detail.SetBounds(left, artist.Text.Length == 0 ? middle - line / 2 : middle, width, line);
    }

    internal void SetCover(Image image)
    {
        cover.Replace(image);
        hasCover = image != null;
        LayoutTrack();
    }

    internal void Present(string status, string description, bool paused)
    {
        heading.Text = status;
        int split = status == "Watching Spotify" ? description.IndexOf(" - ", StringComparison.Ordinal) : -1;
        if (status == "Watching Spotify" && split < 0) split = description.IndexOf(" — ", StringComparison.Ordinal);
        string track=split>0?description:null;
        currentSong=track;
        UpdateSongHeart();
        artist.Text = split > 0 ? description.Substring(0, split) : "";
        artist.Visible = split > 0;
        detail.ForeColor = split > 0 ? ForeColor : artist.ForeColor;
        detail.Text = split > 0 ? description.Substring(split + 3) : description;
        LayoutTrack();
        Toggle.Text = paused ? "Resume watching" : "Pause watching";
    }

    internal void Reveal()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    internal void BindHistory(History history)
    {
        songHistory=history;
        songHeart.Click+=delegate{history.ToggleFavorite(currentSong);};
        float scale = ClientSize.Width / 640f;
        var page = new Panel { Visible=false, Tag="historySurface", BackColor=Color.Transparent,
            Padding=new Padding((int)(52*scale),(int)(66*scale),(int)(52*scale),(int)(30*scale)) };
        var heading = new Label { Text="Listening history", Dock=DockStyle.Top, Height=(int)(66*scale), Font=new Font("Georgia",32f) };
        var subtitle = new Label { Dock=DockStyle.Top, Height=(int)(40*scale) };
        var list = new HistoryRows(history,scale){Dock=DockStyle.Fill};
        bool saved=false;
        int side=(int)(36*scale);
        var library=new HeartButton{Size=new Size(side,side),Anchor=AnchorStyles.Right|AnchorStyles.Top};
        heading.Controls.Add(library);
        heading.SizeChanged+=delegate{library.Location=new Point(heading.Width-side,(heading.Height-side)/2);};
        Action refresh=delegate{
            UpdateSongHeart();
            if(!page.Visible)return;
            heading.Text=saved?"Hearted songs":"Listening history";
            library.Filled=saved;
            library.AccessibleName=saved?"Back to listening history":"Open hearted songs";
            library.Invalidate();
            int count=list.Reload(saved);
            subtitle.Text=history.Notice??(saved?(count==0?"No hearted songs yet.":"Saved songs · Most recent first"):
                (count==0?"No plays recorded in the past 3 days.":"Past 3 days · Most recent first"));
        };
        library.Click+=delegate{saved=!saved;refresh();};
        page.VisibleChanged+=delegate{if(!page.Visible)saved=false;else refresh();};
        history.Changed+=refresh;
        page.Controls.AddRange(new Control[]{list,subtitle,heading});
        Controls.Add(page);
        InstallNavigation(page, refresh, scale);

    }
}
