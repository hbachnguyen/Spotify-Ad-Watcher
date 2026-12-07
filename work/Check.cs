using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
class Check
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    static int Main()
    {
        string path = Path.GetFullPath("Fixture.exe");
        if (!Playback.RestrictedPlayback("LISTEN NOW", true, false, false) ||
            !Playback.RestrictedPlayback("Unfamiliar campaign", true, false, false) ||
            Playback.RestrictedPlayback("Artist - Song", true, false, false) ||
            Playback.RestrictedPlayback("Promo", false, false, false) ||
            Playback.RestrictedPlayback("Promo", true, null, false) ||
            Playback.RestrictedPlayback("Promo", true, true, false) ||
            Playback.RestrictedPlayback("Promo", true, false, true)) return 8;
        if (!Watcher.IsAd("Levi’s") || !Watcher.IsAd("Levi's") || Watcher.IsAd("Artist - Levi’s") ||
            !Playback.SponsoredBreak("Brand", "Brand", "", "", "Advertisement • 1 of 3", false, true, false) ||
            !Playback.SponsoredBreak("Brand", "Brand", "", "", "", false, false, false) ||
            Playback.SponsoredBreak("Song", "Song", "Singer", "", "", false, false, false) ||
            Playback.SponsoredBreak("Song", "Previous title", "", "", "Advertisement", false, false, false)) return 7;
        Console.WriteLine("Sponsor titles, ad metadata and ordinary-track exclusions passed.");
        string statsFile = Path.GetFullPath("stats-test-" + Guid.NewGuid() + ".xml");
        try
        {
            var stats = new Statistics(statsFile);
            var today = DateTime.Today.AddHours(12);
            var yesterday = stats.Detect(today.AddDays(-1).ToUniversalTime());
            stats.Returned(yesterday, 6000);
            stats.Returned(stats.Detect(today.ToUniversalTime()), 2000);
            stats.Detect(today.ToUniversalTime());
            stats = new Statistics(statsFile);
            var all = stats.Range(false, today);
            var durations = all.Where(x => x.RestartMilliseconds.HasValue).Select(x => x.RestartMilliseconds.Value).ToArray();
            if (all.Length != 3 || stats.Range(true,today).Length != 2 || durations.Length != 2 ||
                Statistics.MedianSeconds(durations) != 4 || Statistics.MedianSeconds(new long[0]) != null ||
                Statistics.MedianSeconds(new long[] { 500, 250, 800 }) != .5) return 4;
        }
        finally { File.Delete(statsFile); }
        Console.WriteLine("Stats persistence, local date filters, pending outcomes and medians passed.");
        Console.WriteLine("Spotify logo state: " + Playback.ReadMotion().GetAwaiter().GetResult());
        string log = "fixture-starts.txt";
        File.WriteAllText(log, "");
        if (!Watcher.IsAd("Advertisement") || !Watcher.IsAd("spotify:ad:abc123") ||
            !Watcher.IsAd(" \u2014 ") || Watcher.IsAd("") || Watcher.IsAd("Artist \u2014 Song") ||
            Watcher.IsAd("Spotify Free") || Watcher.IsAd("Artist - Advertisement")) return 2;
        using (var first = Process.Start(path))
        {
            try
            {
                first.WaitForInputIdle(5000);
                for (int i = 0; i < 50 && File.ReadAllLines(log).Length == 0; i++) Thread.Sleep(100);
                first.Refresh();
                Watcher.Restart(first, path).GetAwaiter().GetResult();
                if (!Watcher.ObserveReturn(path, first.Id).GetAwaiter().GetResult()) return 5;
                for (int i = 0; i < 50 && File.ReadAllLines(log).Length < 2; i++) Thread.Sleep(100);
                string[] starts = File.ReadAllLines(log);
                if (!first.HasExited || starts.Length != 2 || starts[0] == starts[1]) return 3;
                using (var reopened = Process.GetProcessById(int.Parse(starts[1])))
                    if (!IsIconic(reopened.MainWindowHandle)) return 6;
                Console.WriteLine("Restarted test player window is minimized.");
                Console.WriteLine("Title checks and close/relaunch integration passed.");
                return 0;
            }
            finally
            {
                foreach (Process p in Process.GetProcessesByName("Fixture"))
                    using (p) if (p.MainModule.FileName == path) p.Kill();
            }
        }
    }
}
