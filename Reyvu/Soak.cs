#if DEBUG
using System.Diagnostics;
using Media = Reyvu.Core.Media;
using Reyvu.Core;

namespace Reyvu;

public partial class MainWindow
{
    async Task PlaybackSoak(string dir)
    {
        string report = Path.Combine(dir, "soak.csv");
        File.WriteAllText(report, "seconds,media_ms,working_set_bytes,private_bytes,handles\n");
        try
        {
            var path = Path.GetFullPath(Path.Combine(dir, "soak.mp4"));
            if (!File.Exists(path)) throw new FileNotFoundException("Missing soak.mp4");
            // Prevent normal desktop input from closing the test video.
            ShowInTaskbar = false;
            WindowState = System.Windows.WindowState.Normal;
            Left = System.Windows.SystemParameters.VirtualScreenLeft - ActualWidth - 100;
            IsEnabled = false;
            isMuted = true;
            Start(new Media("soak", "Local test", Kind.Movie, new Uri(path).AbsoluteUri));
            using var process = Process.GetCurrentProcess();
            var clock = Stopwatch.StartNew();
            long previous = 0;
            do
            {
                await Task.Delay(TimeSpan.FromSeconds(30));
                process.Refresh();
                long elapsed = (long)clock.Elapsed.TotalSeconds;
                long time = backend?.TimeMs ?? -1;
                File.AppendAllText(report, $"{elapsed},{time},{process.WorkingSet64},{process.PrivateMemorySize64},{process.HandleCount}\n");
                if (time <= previous || Math.Abs(time - elapsed * 1000) > 5000)
                    throw new InvalidOperationException($"Playback stalled or fell behind. Engine={activeEngineKind}, Active={current != null}, state={backend?.State}, ended={ended}, length={backend?.LengthMs}, paused={userPaused}");
                previous = time;
            } while (previous < 1_800_000);
            File.AppendAllText(report, "PASS\n");
        }
        catch (Exception ex)
        {
            File.AppendAllText(report, $"FAIL {ex.GetType().Name}: {ex.Message}\n");
        }
        finally { Close(); }
    }
}
#endif
