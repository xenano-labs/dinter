using System.Diagnostics;

namespace Dinter.Desktop;

// Play only the verified embedded WAV, with a fixed system player and no shell.
internal sealed class PageRecording : IDisposable
{
    private readonly CancellationTokenSource stop = new();

    public static IDisposable? Play(byte[] wav, bool loop)
    {
        if (OperatingSystem.IsWindows()) return null;
        string player = OperatingSystem.IsMacOS() ? "/usr/bin/afplay" : "/usr/bin/aplay";
        if (!File.Exists(player)) return null;
        var recording = new PageRecording();
        _ = Task.Run(() => recording.RunAsync(player, wav, loop));
        return recording;
    }

    private async Task RunAsync(string player, byte[] wav, bool loop)
    {
        var token = stop.Token;
        string path = Path.Combine(Path.GetTempPath(), $"Dinter-{Guid.NewGuid():N}.wav");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var file = new FileStream(path, options))
                await file.WriteAsync(wav, token);
            do
            {
                token.ThrowIfCancellationRequested();
                using var process = Process.Start(new ProcessStartInfo(player)
                {
                    UseShellExecute = false, ArgumentList = { path }
                });
                if (process == null) return;
                using var cancel = token.Register(() =>
                {
                    try { process.Kill(); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                });
                await process.WaitForExitAsync();
                if (process.ExitCode != 0 || !loop) return;
                await Task.Delay(50, token);
            } while (!token.IsCancellationRequested);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            OperationCanceledException or System.ComponentModel.Win32Exception) { }
        finally
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    public void Dispose() => stop.Cancel();
}
