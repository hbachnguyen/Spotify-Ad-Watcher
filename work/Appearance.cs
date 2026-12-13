using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class WatcherWindow
{
    sealed class MenuButton : Button
    {
        internal MenuButton(){DoubleBuffered=true;AccessibleName="Menu";Cursor=Cursors.Hand;}
        protected override void OnPaint(PaintEventArgs e){
            PaintSurface(this,e.Graphics);
            float x=Width/2f,y=Height/2f,half=Width*.29f;
            using(var pen=new Pen(ForeColor,Math.Max(1f,Height*.037f))){
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                pen.StartCap=pen.EndCap=LineCap.Round;
                for(int i=-1;i<=1;i++)e.Graphics.DrawLine(pen,i==1?x:x-half,y+i*Height*.14f,x+half,y+i*Height*.14f);
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2));
        }
    }
    sealed class NavigationRenderer : ToolStripProfessionalRenderer
    {
        readonly Func<Color[]> palette;
        readonly int radius;
        internal NavigationRenderer(Func<Color[]> palette,int radius){this.palette=palette;this.radius=radius;RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(e.ToolStrip.BackColor);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,new Rectangle(radius*5,0,e.Item.Width-radius*7,e.Item.Height),
                e.Item.ForeColor,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var item=(ToolStripMenuItem)e.Item;
            if(!item.Checked && !item.Selected)return;
            var p=palette();e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var fill=new SolidBrush(item.Selected?p[4]:Color.FromArgb(18,p[1]))) e.Graphics.FillRectangle(fill,0,0,item.Width,item.Height);
            if(item.Checked){
                float x=2f*radius, y=item.Height/2f;
                using(var pen=new Pen(p[2],radius*.24f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    pen.LineJoin=LineJoin.Round;
                    e.Graphics.DrawLines(pen,new[]{new PointF(x,y),new PointF(x+.55f*radius,y+.55f*radius),
                        new PointF(x+1.65f*radius,y-.55f*radius)});
                }
            }
        }
    }
    static readonly string[] names = {"Porcelain","Graphite","Sage","Midnight","Dune","Plum","Frosted Glass"};
    static readonly string[] colors = {
        "FDFBF8 292522 665F58 F1EDE7 DED8CF 99583C FFFFFF",
        "232323 F4F0EA C2BBB3 333332 444443 DDA17F 251C17",
        "F3F5EE 27332C 526257 E5EADF CBD5C5 52705B FFFFFF",
        "192431 EDF2F6 B1C0D0 243344 34485B 9AB4D0 152330",
        "F7F0E4 382F26 6B5C4E EEE3D2 D9CBB8 875F43 FFFFFF",
        "302832 F7EEF3 CBBCC9 403443 554558 D8ADC5 30232E","242428 F7F8FA D2D6DB 393F47 555D67 B7CADC 19232C"};
    sealed class PaletteCard : Button {
        internal Color[] Swatches;
        internal Func<bool> Selected;
        internal Func<Color> Accent;
        internal PaletteCard(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;PaintSurface(this,g);g.SmoothingMode=SmoothingMode.AntiAlias;
            float unit=Height/70f;
            RangeSelector.FillRound(g,0,0,Width,Height,7*unit,Selected()||Focused&&ShowFocusCues?Accent():BackColor);
            RangeSelector.FillRound(g,unit,unit,Width-2*unit,Height-2*unit,6*unit,BackColor);
            int x=(int)(13*unit),y=x,w=Width-2*x,h=(int)(14*unit);
            RangeSelector.FillRound(g,x,y,w,h,4*unit,Swatches[0]);
            var state=g.Save();g.SetClip(new Rectangle(x+w/3,y,w-w/3,h));
            RangeSelector.FillRound(g,x,y,w,h,4*unit,Swatches[5]);g.Restore(state);
            using(var brush=new SolidBrush(Swatches[4]))g.FillRectangle(brush,x+w/3,y,w/3+1,h);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(x,(int)(32*unit),w,(int)(29*unit)),ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        }
    }
    readonly string data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
    string ImageDir { get { return Path.Combine(data,"Backgrounds"); } }
    string selection = "";
    int theme;
    enum GlassSource { Live, Wallpaper, Image }
    GlassSource glassSource;
    bool HasThemeImage { get { return selection!="" && File.Exists(Path.Combine(ImageDir,selection)); } }
    bool Glass { get { return names[theme]=="Frosted Glass"; } }
    Color[] Palette(int index) { return colors[index].Split(' ').Select(x=>ColorTranslator.FromHtml("#"+x)).ToArray(); }
    void SaveTheme() {
        try {
            Directory.CreateDirectory(data);
            string path=Path.Combine(data,"appearance.txt");
            File.WriteAllLines(path+".tmp",new[]{names[theme],selection,glassSource.ToString().ToLowerInvariant(),TopMost?"pinned":"unpinned"});
            if(File.Exists(path)) File.Replace(path+".tmp",path,null); else File.Move(path+".tmp",path);
        } catch(Exception e){MessageBox.Show(this,e.Message,"Saving appearance");}
    }
    void StyleChildren(Control parent,Color[] p) {
        foreach(Control c in parent.Controls){
            c.ForeColor=p[1];
            if(c is Label || c==mark || c is HistoryRows || Equals(c.Tag,"historySurface") || Equals(c.Tag,"backgroundSurface")) c.BackColor=Color.Transparent;
            else if(c is Button) c.BackColor=p[3];
            else if(c is Panel && c.Height<=3)c.BackColor=p[4];
            else c.BackColor=p[0];
            StyleChildren(c,p);
        }
    }
    internal static void PaintSurface(Control control,Graphics g){
        var form=control.FindForm();
        if(form==null || control.Parent.BackColor.A==255 && control.Parent!=form){g.Clear(control.Parent.BackColor);return;}
        if(ClearGlass(form,g))return;
        g.Clear(form.BackColor);
        if(form.BackgroundImage==null)return;
        Point offset=form.PointToClient(control.PointToScreen(Point.Empty));
        g.DrawImageUnscaled(form.BackgroundImage,-offset.X,-offset.Y);
    }
    bool ThemeImageMode { get { return Glass && glassSource==GlassSource.Image; } }
    void ApplyAppearance(){
        // A minimized form has no client pixels. Keep its last valid image.
        if(ThemeImageMode && (ClientSize.Width<1 || ClientSize.Height<1 || WindowState==FormWindowState.Minimized))return;
        var p=Palette(theme);
        ConfigureGlass(p);
        BackColor=p[0];ForeColor=p[1];clay=p[5];
        StyleChildren(this,p);Toggle.BackColor=p[5];Toggle.ForeColor=p[6];artist.ForeColor=lastBreak.ForeColor=p[2];
        PrepareBackground();
        if(acrylicActive)ranges.BackColor=Color.FromArgb(36,36,40);

        if(ThemeImageMode && HasThemeImage){
            // A saved image uses window coordinates and the same blur/tint as desktop mode.
            var plan=new WallpaperPlan{Style="10",DesktopColor=p[0]};
            plan.Panels.Add(new WallpaperPlan.Panel{Path=Path.Combine(ImageDir,selection),Bounds=ClientRectangle});
            try{BackgroundImage=plan.Render(ClientRectangle);}
            catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(OutOfMemoryException){}
        }else if(!Glass && HasThemeImage){
            using(var source=new Bitmap(Path.Combine(ImageDir,selection))){
                var b=new Bitmap(ClientSize.Width,ClientSize.Height);
                using(var g=Graphics.FromImage(b)){
                    float ratio=Math.Max((float)b.Width/source.Width,(float)b.Height/source.Height);
                    float w=source.Width*ratio,h=source.Height*ratio;
                    g.DrawImage(source,(b.Width-w)/2,(b.Height-h)/2,w,h);
                    using(var fade=new LinearGradientBrush(new Rectangle(0,0,b.Width,b.Height),Color.FromArgb(165,p[0]),p[0],45f)){
                        fade.InterpolationColors=new ColorBlend{Positions=new[]{0f,.68f,1f},Colors=new[]{Color.FromArgb(165,p[0]),p[0],p[0]}};
                        g.FillRectangle(fade,0,0,b.Width,b.Height);
                    }
                } BackgroundImage=b;
            }
        }
        Invalidate(true);
    }
    void InstallImageRestore(){
        bool suspended=false, queued=false;
        EventHandler check=delegate{
            if(Disposing || IsDisposed)return;
            if(!Visible || WindowState==FormWindowState.Minimized){
                suspended=true;
                return;
            }
            if(ClientSize.Width<1 || ClientSize.Height<1)return;
            if(!suspended && !(ThemeImageMode && BackgroundImage!=null && BackgroundImage.Size!=ClientSize))return;
            suspended=false;
            if(queued || NeedsSystemGlass || selection.Length==0 || !IsHandleCreated)return;
            queued=true;
            // Rebuild after Windows has restored the client surface and laid out its children.
            BeginInvoke((MethodInvoker)delegate{
                queued=false;
                if(IsDisposed || Disposing || !Visible || WindowState==FormWindowState.Minimized ||
                   NeedsSystemGlass || selection.Length==0 || ClientSize.Width<1 || ClientSize.Height<1)return;
                // Reuse the frosted bitmap immediately, including when restoring
                // from the tray. Re-render only if missing or the DPI changed.
                if(!ThemeImageMode || BackgroundImage==null || BackgroundImage.Size!=ClientSize)
                    ApplyAppearance();
                Refresh();
            });
        };
        VisibleChanged+=check;
        Resize+=check;
    }
    sealed class GlassMenuButton : Button {
        internal GlassMenuButton(){
            DoubleBuffered=true;
            AccessibleName="Frosted Glass options";
            Cursor=Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float unit=Height/26f;
            if(ClientRectangle.Contains(PointToClient(MousePosition)) || Focused && ShowFocusCues)
                RangeSelector.FillRound(g,0,0,Width,Height,5*unit,Color.FromArgb(26,ForeColor));
            using(var ink=new SolidBrush(ForeColor))
                for(int i=-1;i<=1;i++)g.FillEllipse(ink,Width/2f+(i*5-1.3f)*unit,Height/2f-1.3f*unit,2.6f*unit,2.6f*unit);
        }
    }
    void AddGlassMenu(Panel prefs,Button tile,int index,Func<int,int> px,Action openImages){
        var dots=new GlassMenuButton{
            Bounds=new Rectangle(tile.Right-px(38),tile.Top+px(34),px(30),px(26))};
        prefs.Controls.Add(dots);
        dots.BringToFront();
        var menu=new ContextMenuStrip{DropShadowEnabled=false,AutoSize=false,ShowImageMargin=false,
            ShowCheckMargin=false,Font=Font,Padding=new Padding(0,px(6),0,px(6)),
            Renderer=new NavigationRenderer(()=>Palette(theme),px(6))};
        menu.LayoutStyle=ToolStripLayoutStyle.Flow;
        var flow=(FlowLayoutSettings)menu.LayoutSettings;
        flow.FlowDirection=FlowDirection.TopDown;
        flow.WrapContents=false;
        var namesBySource=new[]{"Live background","Desktop wallpaper","Theme image"};
        menu.Size=new Size(px(178),namesBySource.Length*px(32)+menu.Padding.Vertical);
        for(int i=0;i<namesBySource.Length;i++){
            var source=(GlassSource)i;
            var item=new ToolStripMenuItem(namesBySource[i]){AutoSize=false,Size=new Size(menu.ClientSize.Width,px(32)),
                Margin=Padding.Empty,Padding=Padding.Empty};
            item.Click+=delegate{
                theme=index;
                glassSource=source;
                ApplyAppearance();
                SaveTheme();
                if(source==GlassSource.Image && !HasThemeImage)openImages();
            };
            menu.Items.Add(item);
        }
        menu.Opening+=delegate{
            var p=Palette(theme);
            menu.BackColor=p[3];
            foreach(ToolStripMenuItem item in menu.Items){
                item.ForeColor=p[1];
                item.Checked=item==menu.Items[(int)glassSource];
            }
        };
        dots.ContextMenuStrip=menu;
        dots.Click+=delegate{menu.Show(prefs,new Point(tile.Right-menu.Width,tile.Bottom+px(4)));};
        dots.Disposed+=delegate{menu.Dispose();};
    }

    // Composite only the navigation area. The header animation and the
    // top-level Acrylic window keep their normal paint paths.
    sealed class PageHost : Panel {
        protected override CreateParams CreateParams {
            get {
                const int WS_EX_COMPOSITED=0x02000000;
                var cp=base.CreateParams;
                cp.ExStyle|=WS_EX_COMPOSITED;
                return cp;
            }
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            PaintSurface(this,e.Graphics);
        }
    }

    void InstallNavigation(Panel historyPage,float scale){
        Func<int,int> px=n=>(int)Math.Round(n*scale);
        var host=new PageHost{Tag="backgroundSurface",
            Bounds=new Rectangle(0,px(70),ClientSize.Width,ClientSize.Height-px(70))};
        var overview=new Panel{Tag="backgroundSurface",Bounds=host.ClientRectangle};
        var restarts=new Panel{Tag="backgroundSurface"};
        var prefs=new Panel{Tag="backgroundSurface"};
        var library=new Panel{Tag="backgroundSurface"};
        // Preserve the scaled coordinates of the existing overview controls.
        foreach(var c in Controls.Cast<Control>().Where(c=>c!=historyPage && (c.Top>=host.Top || c==songHeart)).ToArray()){
            c.Top-=host.Top;
            overview.Controls.Add(c);
        }
        host.Controls.Add(overview);
        foreach(var page in new[]{historyPage,prefs,library,restarts}){
            page.Dock=DockStyle.None;
            page.Bounds=host.ClientRectangle;
            page.Visible=false;
            host.Controls.Add(page);
        }
        Controls.Add(host);
        Panel current=overview;
        Action<Panel> show=destination=>{
            var next=destination??overview;
            if(next==current)return;
            host.SuspendLayout();
            try{
                cover.SetOverview(next==overview);
                next.BringToFront();
                next.Show();
                if(next==restarts)refreshRestarts();
                current.Hide();
                current=next;
            }finally{
                host.ResumeLayout(true);
            }
            host.Invalidate(true);
            host.Update();
        };

        foreach(var c in Controls.Cast<Control>().Where(c=>c==mark || c.Text=="Spotify Ad Watcher")){c.Cursor=Cursors.Hand;c.Click+=delegate{show(null);};}
        Func<Control,string,int,int,int,int,Button> button=(parent,text,x,y,w,h)=>{
            var b=new RoundedButton{Text=text,Bounds=new Rectangle(px(x),px(y),px(w),px(h)),Cursor=Cursors.Hand};parent.Controls.Add(b);return b;};
        Action<Control,string> title=(parent,text)=>parent.Controls.Add(new Label{Text=text,AutoSize=true,Location=new Point(px(48),px(66)),Font=new Font("Georgia",32)});
        title(restarts,"Restart history");
        var log=new RestartLog{Tag="backgroundSurface",
            Bounds=new Rectangle(px(52),px(148),px(536),px(385)),TabStop=true,AccessibleName="Restart details"};
        restarts.Controls.Add(log);
        refreshRestarts=delegate{
            if(!restarts.Visible || displayedStats==null)return;
            var records=displayedStats.Range(false,DateTime.Today).Reverse();
            var entries=records.Select(r=>r.ConfirmedUtc.ToLocalTime().ToString("MMM d, yyyy · h:mm:ss tt")+"   |   "+
                (r.RestartMilliseconds.HasValue?"Reopened in "+(r.RestartMilliseconds.Value/1000.0).ToString("0.0")+" s":r==currentRestart?"Restarting…":"Return unconfirmed")+
                Environment.NewLine+(r.Reason??"Reason not recorded")+Environment.NewLine+
                (string.IsNullOrWhiteSpace(r.WindowsMedia)?(r.Reason==null?"Windows media not recorded":"Windows media unavailable"):r.WindowsMedia)).ToArray();
            log.Text=entries.Length==0?"No restarts recorded yet.":string.Join(Environment.NewLine+Environment.NewLine,entries);
        };
        title(prefs,"Personalization");title(library,"Image library");
        var hamburger=new MenuButton{Bounds=new Rectangle(px(550),px(36),px(38),px(36))};Controls.Add(hamburger);
        var menu=new ContextMenuStrip { DropShadowEnabled=false,AutoSize=false, ShowImageMargin=false, ShowCheckMargin=false, Font=Font,
            Padding=new Padding(0,px(8),0,px(8)), Renderer=new NavigationRenderer(()=>Palette(theme),px(6)) };
        menu.Items.Add("Overview",null,delegate{show(null);});menu.Items.Add("History",null,delegate{show(historyPage);});menu.Items.Add("Restart history",null,delegate{show(restarts);});menu.Items.Add("Personalization",null,delegate{show(prefs);});
        var pin=new ToolStripMenuItem("Always on top");
        pin.Click+=delegate{TopMost=!TopMost;pin.Checked=TopMost;SaveTheme();};
        menu.Items.Add(pin);
        foreach(ToolStripMenuItem item in menu.Items){
            item.AutoSize=false;item.Size=new Size(px(154),px(30));
            item.Padding=Padding.Empty;item.Margin=Padding.Empty;
        }
        hamburger.ContextMenuStrip=menu;hamburger.Disposed+=delegate{menu.Dispose();};
        menu.LayoutStyle=ToolStripLayoutStyle.Flow;
        var flow=(FlowLayoutSettings)menu.LayoutSettings;
        flow.FlowDirection=FlowDirection.TopDown;flow.WrapContents=false;
        menu.Opened+=delegate{
            int square=1;
            DwmSetWindowAttribute(menu.Handle,33,ref square,sizeof(int));
            foreach(ToolStripItem row in menu.Items)row.Width=menu.ClientSize.Width;
        };
        menu.Size=new Size(px(154)+menu.Padding.Horizontal,menu.Items.Count*px(30)+menu.Padding.Vertical);
        hamburger.Click+=delegate{
            var palette=Palette(theme);menu.BackColor=palette[0];
            int active=historyPage.Visible?1:(restarts.Visible?2:(prefs.Visible||library.Visible?3:0));
            for(int i=0;i<menu.Items.Count;i++){menu.Items[i].ForeColor=palette[1];((ToolStripMenuItem)menu.Items[i]).Checked=menu.Items[i]==pin?TopMost:i==active;}
            menu.Show(hamburger,new Point(hamburger.Width-menu.Width,hamburger.Height+px(5)));
        };
        prefs.Controls.Add(new Label{Text="Themes",AutoSize=true,Font=new Font(Font,FontStyle.Bold),Location=new Point(px(52),px(149))});
        Action appearance=ApplyAppearance;
        Action gallery=null;
        Action openImages=delegate{gallery();show(library);};
        for(int i=0;i<names.Length;i++){
            int index=i;var b=new PaletteCard{Text=names[i],Swatches=Palette(i),Selected=()=>theme==index,Accent=()=>clay,
                Bounds=new Rectangle(px(52+(i%3)*182),px(184+(i/3)*82),px(171),px(70)),Cursor=Cursors.Hand};
            prefs.Controls.Add(b);b.Click+=delegate{theme=index;appearance();SaveTheme();};
            if(names[index]=="Frosted Glass")AddGlassMenu(prefs,b,index,px,openImages);
        }
        var plus=button(prefs,"+",234,348,171,62);plus.Font=new Font("Segoe UI Light",19);plus.AccessibleName="Open image library";
        button(prefs,"Back to overview",52,435,152,40).Click+=delegate{show(null);};
        var upload=button(library,"Upload image",52,153,145,38);
        library.Controls.Add(new Label{Text="PNG, JPG, WebP · 20 MB max · 1280 × 1280 px suggested",AutoSize=true,Location=new Point(px(52),px(205)),Font=new Font("Segoe UI",9)});
        var grid=new FixedGallery{Tag="backgroundSurface",Bounds=new Rectangle(px(48),px(240),px(540),px(225))};library.Controls.Add(grid);
        gallery=delegate{
            grid.ClearCards();
            if(!Directory.Exists(ImageDir))return;
            foreach(string path in Directory.GetFiles(ImageDir,"*.png")){
                string id=Path.GetFileName(path);
                var cell=new Panel{Size=new Size(px(130),px(86)),Margin=new Padding(px(4))};
                var pic=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand,AccessibleName="Select background",BackColor=id==selection?clay:BackColor};
                using(var src=new Bitmap(path))pic.Image=new Bitmap(src,Math.Max(1,(int)(src.Width*(130.0/Math.Max(src.Width,src.Height)))),Math.Max(1,(int)(src.Height*(130.0/Math.Max(src.Width,src.Height)))));
                pic.Disposed+=delegate{pic.Image.Dispose();};
                pic.Click+=delegate{selection=selection==id?"":id;appearance();SaveTheme();gallery();};
                cell.Controls.Add(pic);var trash=button(cell,"🗑",101,57,27,27);trash.Font=new Font("Segoe UI Symbol",11);trash.AccessibleName="Delete background";trash.BringToFront();
                trash.BackColor=Palette(theme)[3];trash.ForeColor=ForeColor;
                trash.Click+=delegate{try{File.Delete(path);if(selection==id){selection="";appearance();SaveTheme();}gallery();}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
                grid.AddCard(cell);
            }
        };
        plus.Click+=delegate{openImages();};
        button(library,"Back to themes",52,490,150,38).Click+=delegate{show(prefs);};
        upload.Click+=delegate{using(var picker=new OpenFileDialog{Multiselect=true,Filter="Images|*.png;*.jpg;*.jpeg;*.webp"}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            foreach(string path in picker.FileNames){try{
                if(new FileInfo(path).Length>20*1024*1024)throw new IOException("Maximum size is 20 MB.");
                Directory.CreateDirectory(ImageDir);
                var decode=new System.Windows.Media.Imaging.BitmapImage();decode.BeginInit();decode.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;decode.UriSource=new Uri(path);decode.EndInit();
                double ratio=Math.Min(1,1280.0/Math.Max(decode.PixelWidth,decode.PixelHeight));
                var scaled=new System.Windows.Media.Imaging.TransformedBitmap(decode,new System.Windows.Media.ScaleTransform(ratio,ratio));
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(scaled));
                string id=Guid.NewGuid().ToString("N")+".png";
                using(var buffer=new MemoryStream()){encoder.Save(buffer);File.WriteAllBytes(Path.Combine(ImageDir,id),buffer.ToArray());}
                selection=id;
            }catch(Exception ex){MessageBox.Show(this,Path.GetFileName(path)+"\n"+ex.Message,"Import image");}}
            appearance();SaveTheme();gallery();
        }};
        string settings=Path.Combine(data,"appearance.txt");
        TopMost=true;
        if(File.Exists(settings)){
            var lines=File.ReadAllLines(settings);
            theme=Math.Max(0,Array.IndexOf(names,lines.FirstOrDefault()));
            // Single-mode builds used three lines with the pin on line three.
            if(lines.Length>=4){
                if(lines[2]=="wallpaper")glassSource=GlassSource.Wallpaper;
                else if(lines[2]=="image")glassSource=GlassSource.Image;
            }
            int pinLine=lines.Length>=4 ? 3 : 2;
            TopMost=lines.Length<=pinLine || lines[pinLine]!="unpinned";
            if(lines.Length>1 && System.Text.RegularExpressions.Regex.IsMatch(lines[1],@"\A[0-9a-f]{32}\.png\z"))selection=lines[1];
        }
        appearance();
        InstallWallpaper();
        InstallImageRestore();
    }
}

