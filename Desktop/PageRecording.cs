using System.Diagnostics;
using System.Buffers.Binary;
using System.Globalization;

namespace Dinter.Desktop;

// Play only the verified embedded WAV, with a fixed system player and no shell.
internal sealed class PageRecording : Documentos.IVolumeTrack
{
    private readonly CancellationTokenSource stop = new();
    private volatile float gain = 1;
    public void SetLevel(double level) => gain = (float)Math.Clamp(level,0,1);

    public static IDisposable? Play(byte[] wav, bool loop, Action<IDisposable> failed)
    {
        if (OperatingSystem.IsMacOS()) return MacRecording.Play(wav, loop);
        const string player = "/usr/bin/aplay";
        if (!File.Exists(player)) return null;
        var recording = new PageRecording { gain = loop ? 0 : 1 };
        _ = Task.Run(() => recording.RunAsync(player, wav, loop, failed));
        return recording;
    }

    private async Task RunAsync(string player, byte[] wav, bool loop, Action<IDisposable> failed)
    {
        var token = stop.Token;
        string path = Path.Combine(Path.GetTempPath(), $"Dinter-{Guid.NewGuid():N}.wav");
        try
        {
            if (loop)
            {
                await StreamLoop(player,wav,token);
                if (!token.IsCancellationRequested) failed(this);
                return;
            }
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var file = new FileStream(path, options))
                await file.WriteAsync(wav, token);
            token.ThrowIfCancellationRequested();
            using var process = Process.Start(new ProcessStartInfo(player)
            {
                UseShellExecute = false, ArgumentList = { path }
            });
            if (process == null) throw new IOException();
            using var cancel = token.Register(() =>
            {
                try { process.Kill(); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            });
            await process.WaitForExitAsync();
            if (process.ExitCode != 0 && !token.IsCancellationRequested) failed(this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            if (!token.IsCancellationRequested) failed(this);
        }
        finally
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    // The native validator accepts only 16-bit little-endian PCM with a 44-byte header.
    // Feed small frames so a volume change cannot be trapped behind a queued file.
    private async Task StreamLoop(string player,byte[] wav,CancellationToken cancel)
    {
        int rate = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24));
        int channels = BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22));
        using var output = Process.Start(new ProcessStartInfo(player)
        {
            UseShellExecute=false, RedirectStandardInput=true,
            ArgumentList = { "-q","-t","raw","-f","S16_LE","-r",rate.ToString(CultureInfo.InvariantCulture),
                "-c",channels.ToString(CultureInfo.InvariantCulture),"--buffer-time=80000" }
        });
        if (output == null) return;
        using var stopOutput = cancel.Register(() =>
        {
            try { output.Kill(); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        var chunk = new byte[rate/50 * channels*2];
        int pos=44;
        float previous=0;
        var clock=Stopwatch.StartNew();
        long bytes=0;
        while (!output.HasExited)
        {
            cancel.ThrowIfCancellationRequested();
            float level=gain;
            for (int i=0;i<chunk.Length;i+=2)
            {
                short sample=BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(pos));
                BinaryPrimitives.WriteInt16LittleEndian(chunk.AsSpan(i),
                    (short)(sample*(previous+(level-previous)*i/chunk.Length)));
                pos+=2;
                if (pos==wav.Length) pos=44;
            }
            previous=level;
            await output.StandardInput.BaseStream.WriteAsync(chunk,cancel);
            bytes+=chunk.Length;
            long wait=bytes*1000/(rate*channels*2)-clock.ElapsedMilliseconds-40;
            if (wait>0) await Task.Delay((int)wait,cancel);
        }
    }

    public void Dispose() => stop.Cancel();
}
