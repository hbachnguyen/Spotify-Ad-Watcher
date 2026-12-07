using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

internal sealed class HistoryRows : FixedViewport
{
    readonly History history;
    readonly int rowHeight,artSize,gap;
    readonly Font songFont,smallFont;
    readonly Dictionary<string,Bitmap> covers=new Dictionary<string,Bitmap>();
    XElement[] rows=new XElement[0];
    internal HistoryRows(History data,float scale){
        history=data;rowHeight=(int)(94*scale);artSize=(int)(70*scale);gap=(int)(14*scale);
        songFont=new Font("Segoe UI Semibold",13f);smallFont=new Font("Segoe UI",9f);
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;TabStop=true;AccessibleName="Played songs";
    }
    internal int Reload(){
        rows=history.Recent.ToArray();ContentHeight(rows.Length*rowHeight);Invalidate();return rows.Length;
    }
    
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;int offset=Offset;
        var used=new HashSet<string>();
        for(int i=offset/rowHeight;i<rows.Length;i++){
            int y=i*rowHeight-offset;if(y>=ClientSize.Height)break;
            var row=rows[i];string key=(string)row.Attribute("cover");
            string path=history.CoverFile(key);
            if(path!=null && System.IO.File.Exists(path)){
                Bitmap b;
                if(!covers.TryGetValue(key,out b)){
                    try{using(var src=new Bitmap(path))b=new Bitmap(src);covers.Add(key,b);}
                    catch(ArgumentException){b=null;}catch(System.IO.IOException){b=null;}
                }
                if(b!=null){used.Add(key);e.Graphics.DrawImage(b,new Rectangle(0,y,artSize,artSize));}
            }
            string[] parts=((string)row.Attribute("track")).Split(new[]{" - "," — "},2,StringSplitOptions.None);
            int x=artSize+gap,w=Math.Max(1,ViewWidth-x-4);
            var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
            int h=artSize/3;
            TextRenderer.DrawText(e.Graphics,parts.Length==2?parts[0]:"",smallFont,new Rectangle(x,y,w,h),ForeColor,flags);
            TextRenderer.DrawText(e.Graphics,parts.Last(),songFont,new Rectangle(x,y+h,w,h+3),ForeColor,flags);
            TextRenderer.DrawText(e.Graphics,((DateTime)row.Attribute("utc")).ToLocalTime().ToString("MMM d, yyyy  ·  h:mm tt"),smallFont,new Rectangle(x,y+2*h+2,w,h),ForeColor,flags);
        }
        foreach(var key in covers.Keys.Where(k=>!used.Contains(k)).ToArray()){covers[key].Dispose();covers.Remove(key);}
    }
    protected override void Dispose(bool disposing){if(disposing){foreach(var b in covers.Values)b.Dispose();songFont.Dispose();smallFont.Dispose();}base.Dispose(disposing);}
}
