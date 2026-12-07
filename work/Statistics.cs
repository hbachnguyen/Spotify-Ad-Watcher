using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

public sealed class BreakRecord
{
    public DateTime ConfirmedUtc; public string Reason; public string WindowsMedia;
    public long? RestartMilliseconds;
}

internal sealed class Statistics
{
    readonly string path;
    readonly XmlSerializer serializer = new XmlSerializer(typeof(List<BreakRecord>));
    List<BreakRecord> records = new List<BreakRecord>();
    bool readable = true;
    internal string StorageNotice { get; private set; }
    internal Statistics(string path)
    {
        this.path = path;
        try
        {
            if (File.Exists(path))
                using (var input = File.OpenRead(path))
                    records = (List<BreakRecord>)serializer.Deserialize(input);
        }
        catch (Exception) { readable = false; StorageNotice = "Saved history unavailable"; }
    }

    internal BreakRecord Detect(DateTime utc, string reason = null, string media = null)
    {
        var entry = new BreakRecord { ConfirmedUtc = utc, Reason = reason, WindowsMedia = media };
        records.Add(entry);
        Save();
        return entry;
    }

    internal void Returned(BreakRecord entry, long milliseconds)
    {
        entry.RestartMilliseconds = milliseconds;
        Save();
    }

    void Save()
    {
        if (!readable) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (var output = File.Create(temp)) serializer.Serialize(output, records);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            StorageNotice = null;
        }
        catch (Exception) { StorageNotice = "Stats could not be saved"; }
    }

    internal BreakRecord[] Range(bool today, DateTime localDay)
    {
        return records.Where(r => !today || r.ConfirmedUtc.ToLocalTime().Date == localDay.Date).ToArray();
    }

    internal static double? MedianSeconds(long[] durations)
    {
        if (durations.Length == 0) return null;
        Array.Sort(durations);
        return (durations[(durations.Length-1)/2] / 2000.0) + (durations[durations.Length/2] / 2000.0);
    }
}
