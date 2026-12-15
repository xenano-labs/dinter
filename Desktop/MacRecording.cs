using System.Runtime.InteropServices;
using Documentos;

namespace Dinter.Desktop;

// Use the system AVAudioPlayer on macOS, where the command-line player cannot
// adjust an already playing loop. All calls are made on the reader UI thread.
internal sealed class MacRecording : IVolumeTrack
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string AVFoundation = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
    private static readonly Lazy<bool> Available = new(() => NativeLibrary.TryLoad(AVFoundation, out _));
    private nint player;

    private MacRecording(nint handle) => player = handle;

    public static MacRecording? Play(byte[] wav, bool loop)
    {
        if (!OperatingSystem.IsMacOS() || !Available.Value) return null;
        var data = InitData(Send(Class("NSData"), Sel("alloc")), Sel("initWithBytes:length:"), wav, (nuint)wav.Length);
        if (data == 0) return null;
        nint handle;
        try
        {
            handle = InitPlayer(Send(Class("AVAudioPlayer"), Sel("alloc")), Sel("initWithData:error:"), data, 0);
        }
        finally { Release(data); }
        if (handle == 0) return null;
        var track = new MacRecording(handle);
        if (loop)
        {
            SetLoops(handle, Sel("setNumberOfLoops:"), -1);
            track.SetLevel(0);
        }
        if (Start(handle, Sel("play")) != 0) return track;
        track.Dispose();
        return null;
    }

    public void SetLevel(double level)
    {
        if (player != 0) SetVolume(player, Sel("setVolume:"), (float)Math.Clamp(level, 0, 1));
    }

    public void Dispose()
    {
        if (player == 0) return;
        Stop(player, Sel("stop"));
        Release(player);
        player = 0;
    }

    // Match each Objective-C signature exactly, in particular the floating-point
    // register for volume and the signed pointer-sized loop count on Apple silicon.
    [DllImport(ObjC, EntryPoint = "objc_getClass")] private static extern nint Class(string name);
    [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern nint Sel(string name);
    [DllImport(ObjC, EntryPoint = "objc_release")] private static extern void Release(nint obj);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Send(nint obj, nint cmd);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint InitData(nint obj, nint cmd, byte[] bytes, nuint length);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint InitPlayer(nint obj, nint cmd, nint data, nint error);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SetLoops(nint obj, nint cmd, nint loops);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SetVolume(nint obj, nint cmd, float gain);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern byte Start(nint obj, nint cmd);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void Stop(nint obj, nint cmd);
}
