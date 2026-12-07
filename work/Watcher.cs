using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Watcher : ApplicationContext
{
    readonly string executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Spotify\Spotify.exe");
    readonly NotifyIcon icon = new NotifyIcon();
    readonly WatcherWindow window = new WatcherWindow();
    readonly EventWaitHandle reveal;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly ToolStripMenuItem status = new ToolStripMenuItem("Watching Spotify");
    readonly ToolStripMenuItem pause = new ToolStripMenuItem("Pause watching");
    readonly ToolStripMenuItem quit = new ToolStripMenuItem("Exit");
    int previousAdPid;
    int consecutiveAdSamples;
    int previousThreshold;
    bool armed = true;
    DateTime resumeUntil;
    string lastError;
    readonly History history = new History();
    DateTime nextHistoryRefresh;
    string coverTrack;
    bool fetchingCover;
    int coverVersion;
    DateTime nextCoverAttempt;

    void SelectCoverTrack(string track)
    {
        if (track == coverTrack) return;
        coverVersion++;
        coverTrack = track;
        nextCoverAttempt = DateTime.MinValue;
        if (track == null) window.SetCover(null);
    }

    async void LoadCover()
    {
        if (coverTrack == null || fetchingCover || DateTime.UtcNow < nextCoverAttempt) return;
        fetchingCover = true;
        int version = coverVersion;
        try {
            var image = await Playback.ReadCover(coverTrack);
            if (window.IsDisposed || version != coverVersion) { if (image != null) image.Dispose(); return; }
            if (image != null) history.SaveCover(coverTrack, image);
            window.SetCover(image);
            nextCoverAttempt = image == null ? DateTime.UtcNow.AddSeconds(5) : DateTime.MaxValue;
        }
        finally { fetchingCover = false; }
    }
    readonly Statistics stats = new Statistics(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
        "Data", "statistics.xml"));
    DateTime statsDay = DateTime.Today;
    BreakRecord pending;

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    internal static bool IsAd(string title)
    {
        return title.Trim() == "\u2014" || Regex.IsMatch(title.Trim(), @"^(?:Advertisement|Spotify Advertisement|Spotify Ad|spotify:ad:[a-z0-9]+|spotifyad[0-9]+|Listen to music, ad-free\.?|Levi['’]s|Ready to start cashmaxxing\?)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal static async Task Restart(Process player, string path)
    {
        player.CloseMainWindow();
        for (int i = 0; i < 15 && !player.HasExited; ++i)
            await Task.Delay(100);
        if (!player.HasExited)
        {
            try { player.Kill(); }
            catch (InvalidOperationException) { if (!player.HasExited) throw; }
        }
        for (int i = 0; i < 50 && !player.HasExited; ++i)
            await Task.Delay(100);
        if (!player.HasExited) throw new IOException("Spotify did not close.");
        await Task.Delay(650);
        // SW_SHOWMINNOACTIVE also asks Windows to leave focus on the user's current app.
        const int showMinimizedWithoutActivation = 7;
        if (ShellExecute(IntPtr.Zero, "open", path, "--minimized", Path.GetDirectoryName(path),
            showMinimizedWithoutActivation).ToInt64() <= 32)
            throw new IOException("Spotify could not be reopened in the background.");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr ShellExecute(IntPtr owner, string verb, string file, string args, string directory, int show);

    Watcher(EventWaitHandle revealSignal)
    {
        reveal = revealSignal;
        window.BindHistory(history);
        window.RangeChanged += delegate { window.ShowStats(stats, pending); };
        window.ShowStats(stats, pending);
        var menu = new ContextMenuStrip();
        status.Enabled = false;
        var open = new ToolStripMenuItem("Open watcher");
        open.Click += delegate { window.Reveal(); };
        menu.Items.AddRange(new ToolStripItem[] { open, status, pause, quit });
        pause.CheckOnClick = true;
        pause.Click += delegate { previousAdPid = 0; resumeUntil = DateTime.MinValue; SetStatus(pause.Checked ? "Paused" : "Watching Spotify"); };
        quit.Click += delegate { ExitThread(); };
        window.QuitRequested += delegate { quit.PerformClick(); };
        window.Toggle.Click += delegate { pause.PerformClick(); };
        pause.EnabledChanged += delegate { window.Toggle.Enabled = pause.Enabled; };
        icon.DoubleClick += delegate { window.Reveal(); };
        icon.Icon = window.Icon;
        icon.ContextMenuStrip = menu;
        icon.Text = "Spotify Ad Watcher";
        icon.Visible = true;
        timer.Interval = 800;
        timer.Tick += Tick;
        SetStatus("Watching Spotify");
        window.Reveal();
        timer.Start();
    }

    void SetStatus(string value, string detail = null)
    {
        SelectCoverTrack(value == "Watching Spotify" ? detail : null);
        if (value != "Watching Spotify") window.Animate(value == "Paused" ? Motion.Hold : Motion.Rest);
        status.Text = value;
        icon.Text = "Spotify Ad Watcher - " + value;
        if (detail == null)
        {
            switch (value)
            {
                case "Paused": detail = "Resume when you want to watch for ads again."; break;
                case "Waiting for Spotify": detail = "Open the Spotify desktop app to start watching."; break;
                case "Checking ad title": detail = "Confirming the ad before restarting Spotify."; break;
                case "Restarting Spotify": detail = "An ad was detected. Reopening the player."; break;
                case "Waiting for music": detail = "Watching for playback to return."; break;
                case "Could not access Spotify": detail = "Trying to reconnect to the desktop player."; break;
                default: detail = "Listening for ad breaks in the desktop player."; break;
            }
        }
        window.Present(value, detail, pause.Checked);
        pause.Text = pause.Checked ? "Resume watching" : "Pause watching";
    }

    async void Tick(object sender, EventArgs e)
    {
        if (reveal.WaitOne(0)) window.Reveal();
        if (DateTime.UtcNow >= nextHistoryRefresh) { history.Refresh(); nextHistoryRefresh = DateTime.UtcNow.AddMinutes(1); }
        if (statsDay != DateTime.Today) { statsDay = DateTime.Today; window.ShowStats(stats, pending); }
        if (pause.Checked) return;
        timer.Stop();
        Process[] players = new Process[0];
        try
        {
            players = Process.GetProcessesByName("Spotify");
            foreach (Process p in players)
            {
                if (p.MainWindowHandle == IntPtr.Zero || !string.Equals(p.MainModule.FileName, executable, StringComparison.OrdinalIgnoreCase)) continue;
                string title = p.MainWindowTitle.Trim();
                var motion = await Playback.ReadMotion();
                string reason = IsAd(title) ? (title == "—" ? "Repeated dash ad marker" : "Recognized ad caption") : (motion == Motion.Play ? await Playback.SponsoredReason(title) : null);
                if (window.IsDisposed || pause.Checked) return;
                if (reason != null)
                {
                    history.Observe(null);
                    // Spotify also uses a lone em dash during breaks. Allow brief title transitions.
                    int requiredSamples = title == "\u2014" ? 3 : 2;
                    consecutiveAdSamples = previousAdPid == p.Id && previousThreshold == requiredSamples ? consecutiveAdSamples + 1 : 1;
                    previousThreshold = requiredSamples;
                    if (armed && consecutiveAdSamples >= requiredSamples)
                    {
                        armed = false;
                        pause.Enabled = quit.Enabled = false;
                        SetStatus("Restarting Spotify");
                        var elapsed = Stopwatch.StartNew();
                        var confirmed = DateTime.UtcNow;
                        pending = stats.Detect(confirmed, reason, await Playback.WindowsNowPlaying());
                        window.ShowStats(stats, pending);
                        try
                        {
                            await Restart(p, executable);
                            if (await ObserveReturn(executable, p.Id))
                                stats.Returned(pending, elapsed.ElapsedMilliseconds);
                        }
                        finally
                        {
                            pending = null;
                            window.ShowStats(stats, null);
                        }
                        resumeUntil = DateTime.UtcNow.AddSeconds(20);
                    }
                    else SetStatus(armed ? "Checking ad title" : "Waiting for music");
                    previousAdPid = p.Id;
                }
                else
                {
                    previousAdPid = 0;
                    if (title.Contains(" - ") || title.Contains(" — "))
                    {
                        armed = true;
                        resumeUntil = DateTime.MinValue;
                    }
                    else if (DateTime.UtcNow < resumeUntil && (title == "Spotify" || title == "Spotify Free" || title == "Spotify Premium"))
                    {
                        // Ask the Spotify window to play. This command does not toggle pause.
                        PostMessage(p.MainWindowHandle, 0x319, p.MainWindowHandle, new IntPtr(46 << 16));
                        resumeUntil = DateTime.MinValue;
                    }
                    if (!window.IsDisposed && !pause.Checked) {
                        if (motion == Motion.Play && (title.Contains(" - ") || title.Contains(" — "))) history.Observe(title);
                        else if (motion == Motion.Rest) history.Observe(null);
                        SetStatus("Watching Spotify", title.Contains(" - ") || title.Contains(" — ") ? title :
                            (motion == Motion.Hold ? coverTrack : null));
                        window.Animate(motion);
                        LoadCover();
                    }
                }
                lastError = null;
                return;
            }
            previousAdPid = 0;
            SetStatus("Waiting for Spotify");
            history.Observe(null);
        }
        catch (Exception ex)
        {
            SetStatus("Could not access Spotify");
            if (lastError != ex.Message) icon.ShowBalloonTip(4000, "Spotify Ad Watcher", ex.Message, ToolTipIcon.Warning);
            lastError = ex.Message;
        }
        finally
        {
            foreach (Process p in players) p.Dispose();
            pause.Enabled = quit.Enabled = true;
            if (!window.IsDisposed) timer.Start();
        }
    }

    internal static async Task<bool> ObserveReturn(string path, int oldPid)
    {
        var wait = Stopwatch.StartNew();
        do
        {
            var candidates = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
            try
            {
                foreach (var candidate in candidates)
                {
                    try {
                        if (candidate.Id != oldPid && candidate.MainWindowHandle != IntPtr.Zero &&
                            string.Equals(candidate.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }
            finally { foreach (var candidate in candidates) candidate.Dispose(); }
            await Task.Delay(200);
        } while (wait.Elapsed < TimeSpan.FromSeconds(30));
        return false;
    }

    protected override void ExitThreadCore()
    {
        timer.Dispose();
        window.Dispose();
        icon.Visible = false;
        icon.ContextMenuStrip.Dispose();
        icon.Dispose();
        base.ExitThreadCore();
    }

    [STAThread]
    static void Main()
    {
        bool first;
        using (var reveal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SpotifyAdWatcher.ShowWindow"))
        using (var mutex = new Mutex(true, @"Local\SpotifyAdWatcher.9f890cab", out first))
        {
            if (!first) { reveal.Set(); return; }
            Application.EnableVisualStyles();
            Application.Run(new Watcher(reveal));
        }
    }
}
