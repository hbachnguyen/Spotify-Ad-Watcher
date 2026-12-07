using System.Linq;
using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Foundation;
using Windows.Storage.Streams;

internal enum Motion { Rest, Hold, Play }

internal static class Playback
{
    static GlobalSystemMediaTransportControlsSessionManager manager;
    static GlobalSystemMediaTransportControlsSession spotify;

    static async Task<T> Result<T>(IAsyncOperation<T> request)
    {
        try {
            for (int i = 0; i < 60 && request.Status == AsyncStatus.Started; i++) await Task.Delay(50);
            if (request.Status == AsyncStatus.Started) request.Cancel();
            return request.GetResults();
        }
        finally { if (request.Status != AsyncStatus.Started) request.Close(); }
    }

    internal static async Task<Bitmap> ReadCover(string windowTitle)
    {
        var session = spotify;
        if (session == null) return null;
        try {
            var media = await Result(session.TryGetMediaPropertiesAsync());
            if (string.IsNullOrWhiteSpace(media.Title) ||
                windowTitle.IndexOf(media.Title, StringComparison.OrdinalIgnoreCase) < 0 || media.Thumbnail == null) return null;
            using (var stream = await Result(media.Thumbnail.OpenReadAsync())) {
                if (stream.Size == 0 || stream.Size > 10 * 1024 * 1024) return null;
                using (var reader = new DataReader(stream.GetInputStreamAt(0))) {
                    var operation = reader.LoadAsync((uint)stream.Size);
                    uint length = await Result<uint>(operation);
                    if (length != stream.Size) return null;
                    var bytes = new byte[length];
                    reader.ReadBytes(bytes);
                    using (var input = new MemoryStream(bytes))
                    using (var image = Image.FromStream(input))
                        return new Bitmap(image, Math.Min(256,image.Width), Math.Min(256,image.Height));
                }
            }
        }
        catch (Exception) { return null; }
    }

    internal static async Task<Motion> ReadMotion()
    {
        try
        {
            if (manager == null)
            {
                var request = GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                for (int i = 0; i < 40 && request.Status == Windows.Foundation.AsyncStatus.Started; i++)
                    await Task.Delay(50);
                if (request.Status != Windows.Foundation.AsyncStatus.Completed) return Motion.Hold;
                manager = request.GetResults();
            }
            Motion result = Motion.Rest;
            spotify = null;
            foreach (var session in manager.GetSessions())
            {
                if (session.SourceAppUserModelId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) < 0) continue;
                spotify = session;
                var status = session.GetPlaybackInfo().PlaybackStatus;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) return Motion.Play;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused ||
                    status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing) result = Motion.Hold;
            }
            return result;
        }
        catch (Exception) { manager = null; return Motion.Hold; }
    }

    internal static bool SponsoredBreak(string window, string title, string artist, string album, string subtitle,
        bool previous, bool next, bool seek)
    {
        if (string.IsNullOrWhiteSpace(window)) return false;
        if (!string.Equals(window.Trim(), title, StringComparison.OrdinalIgnoreCase)) return false;
        foreach (string field in new[] { artist, album, subtitle })
            if (Regex.IsMatch(field ?? "", @"^\s*Advertisement(?:\s*[·•-]\s*\d+\s+of\s+\d+)?\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return true;
        return string.IsNullOrWhiteSpace(artist) && !previous && !next && !seek &&
            !window.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase) &&
            !window.Contains(" - ") && !window.Contains(" — ");
    }

    internal static bool RestrictedPlayback(string window, bool playing, bool? previous, bool? next)
    {
        return playing && !window.Contains(" - ") && !window.Contains(" — ") &&
            previous == false && next == false;
    }

    internal static async Task<string> WindowsNowPlaying()
    {
        var session = spotify;
        if (session == null) return null;
        try {
            var media = await Result(session.TryGetMediaPropertiesAsync());
            return string.Join(" · ", new[]{media.Title,media.Artist,media.Subtitle}.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct());
        } catch (Exception) { return null; }
    }
    internal static async Task<string> SponsoredReason(string window)
    {
        var session = spotify;
        if (session == null || window.Contains(" - ") || window.Contains(" — ")) return null;
        try {
            var info = session.GetPlaybackInfo();
            var controls = info.Controls;
            if (info.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing || controls == null) return null;
            if (RestrictedPlayback(window, true, controls.IsPreviousEnabled, controls.IsNextEnabled)) return "No recognized track; Next and Previous disabled";
            var media = await Result(session.TryGetMediaPropertiesAsync());
            return SponsoredBreak(window, media.Title, media.Artist, media.AlbumTitle, media.Subtitle,
                controls.IsPreviousEnabled, controls.IsNextEnabled, controls.IsPlaybackPositionEnabled) ? "Advertisement label in Windows media metadata" : null;
        }
        catch (Exception) { return null; }
    }
}
