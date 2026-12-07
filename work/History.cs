using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

internal sealed class History
{
    readonly string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "history.xml");
    readonly List<XElement> plays = new List<XElement>();
    readonly List<XElement> favorites=new List<XElement>();
    internal IEnumerable<XElement> Favorites { get { return favorites.AsEnumerable().Reverse(); } }
    internal bool IsFavorite(string track){return favorites.Any(f=>(string)f.Attribute("track")==track);}
    internal void ToggleFavorite(string track){
        if(!readable || string.IsNullOrWhiteSpace(track))return;
        if(favorites.RemoveAll(f=>(string)f.Attribute("track")==track)==0){
            var favorite=new XElement("favorite",new XAttribute("track",track),new XAttribute("utc",DateTime.UtcNow));
            var play=plays.LastOrDefault(p=>(string)p.Attribute("track")==track && p.Attribute("cover")!=null);
            if(play!=null)favorite.SetAttributeValue("cover",(string)play.Attribute("cover"));
            favorites.Add(favorite);
        }
        dirty=true;Refresh();
    }
    string current;
    bool dirty, readable = true;
    internal event Action Changed;
    string Covers { get { return Path.Combine(Path.GetDirectoryName(file), "Covers"); } }
    internal string CoverFile(string key)
    {
        return key != null && Regex.IsMatch(key, @"\A[A-F0-9]{64}\z") ? Path.Combine(Covers,key + ".png") : null;
    }
    internal void SaveCover(string track, Image image)
    {
        var matches = plays.Concat(favorites).Where(p => (string)p.Attribute("track") == track).ToArray();
        if (matches.Length == 0 || !readable) return;
        try {
            using (var thumb = new Bitmap(image))
            using (var bytes = new MemoryStream())
            using (var hash = SHA256.Create()) {
                thumb.Save(bytes, ImageFormat.Png);
                var data = bytes.ToArray();
                string key = BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "");
                Directory.CreateDirectory(Covers);
                string path = CoverFile(key);
                if (!File.Exists(path)) File.WriteAllBytes(path, data);
                foreach (var p in matches) p.SetAttributeValue("cover", key);
                dirty = true;
            }
            Refresh();
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    internal string Notice { get; private set; }
    internal IEnumerable<XElement> Recent { get { return plays.Where(p => (DateTime)p.Attribute("utc") >= DateTime.UtcNow.AddDays(-3)).Reverse(); } }

    internal History()
    {
        try {
            if (File.Exists(file))
                foreach (var play in XDocument.Load(file).Root.Elements().Where(e=>e.Name=="play" || e.Name=="favorite")) {
                    DateTime utc;
                    if (DateTime.TryParse((string)play.Attribute("utc"), out utc) && play.Attribute("track") != null)
                        (play.Name=="play"?plays:favorites).Add(play);
                }
        } catch (Exception) { readable = false; Notice = "Saved history could not be read."; }
        Refresh();
    }

    internal void Observe(string title)
    {
        if (title == current) return;
        current = title;
        if (title == null) return;
        var entry = new XElement("play", new XAttribute("utc", DateTime.UtcNow), new XAttribute("track", title));
        var prior = plays.LastOrDefault(p => (string)p.Attribute("track") == title && p.Attribute("cover") != null);
        if (prior != null) entry.SetAttributeValue("cover", (string)prior.Attribute("cover"));
        plays.Add(entry);
        dirty = true;
        Refresh();
    }

    internal void Refresh()
    {
        if (plays.RemoveAll(p => (DateTime)p.Attribute("utc") < DateTime.UtcNow.AddDays(-3)) > 0) dirty = true;
        if (!dirty) return;
        if (readable) try {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            new XDocument(new XElement("history", plays,favorites)).Save(file + ".tmp");
            if (File.Exists(file)) File.Replace(file + ".tmp", file, null);
            else File.Move(file + ".tmp", file);
            if (Directory.Exists(Covers)) {
                var used = new HashSet<string>(plays.Concat(favorites).Select(p => (string)p.Attribute("cover")));
                foreach (var path in Directory.GetFiles(Covers,"*.png")) {
                    var key = Path.GetFileNameWithoutExtension(path);
                    if (CoverFile(key) != null && !used.Contains(key)) File.Delete(path);
                }
            }
            dirty = false;
            Notice = null;
        } catch (IOException) { Notice = "History could not be saved."; }
          catch (UnauthorizedAccessException) { Notice = "History could not be saved."; }
        if (Changed != null) Changed();
    }
}
