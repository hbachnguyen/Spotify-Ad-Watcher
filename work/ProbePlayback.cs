using System;
using System.Threading.Tasks;
using Windows.Media.Control;

internal static class Playback
{
    static GlobalSystemMediaTransportControlsSessionManager manager;

    internal static async Task<bool> IsPlaying()
    {
        try
        {
            if (manager == null)
            {
                var request = GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                for (int i = 0; i < 40 && request.Status == Windows.Foundation.AsyncStatus.Started; i++)
                    await Task.Delay(50);
                if (request.Status != Windows.Foundation.AsyncStatus.Completed) return false;
                manager = request.GetResults();
            }
            foreach (var session in manager.GetSessions())
            {
                Console.WriteLine(session.SourceAppUserModelId + " " + session.GetPlaybackInfo().PlaybackStatus); if (session.SourceAppUserModelId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    return true;
            }
        }
        catch (Exception ex) { Console.WriteLine(ex); manager = null; }
        return false;
    }
}

