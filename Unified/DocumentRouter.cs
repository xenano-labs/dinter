using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows;
using Documentos.Viewer;
using Dinter.Faithful;
using Documentos;

namespace Dinter.Unified;

internal sealed class DocumentRouter(bool showWindows = true)
{
    internal Window? Current { get; private set; }

    internal async Task<bool> StartAsync(string[] arguments)
    {
        if (arguments is [var path]) return await OpenAsync(path);
        Switch(NewInteractive());
        return true;
    }

    internal async Task<bool> OpenAsync(string path)
    {
        if (IsFixed(path))
        {
            var window = Current as ReaderWindow ?? NewFixed();
            Switch(window);
            return window.OpenDocument(path);
        }
        var interactive = Current as MainWindow ?? NewInteractive();
        Switch(interactive);
        return await interactive.OpenDocumentAsync(path);
    }

    private MainWindow NewInteractive() => new() { RouteFile = OpenAsync, Title = "Dinter 2.0" };

    private ReaderWindow NewFixed() => new() { RouteFile = OpenAsync, Title = UiText.Get("FixedWindowTitle2") };

    private void Switch(Window window)
    {
        if (ReferenceEquals(Current, window)) return;
        Window? previous = Current;
        Current = window;
        Application.Current.MainWindow = window;
        if (showWindows)
        {
            if (previous is { IsVisible: true })
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = previous.Left;
                window.Top = previous.Top;
                window.Width = previous.ActualWidth;
                window.Height = previous.ActualHeight;
                window.WindowState = previous.WindowState;
            }
            window.Show();
        }
        previous?.Close();
    }

    internal static bool IsFixed(string path)
    {
        if (!Path.GetExtension(path).Equals(".dinter", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            using ZipArchive archive = ZipFile.OpenRead(path);
            if (archive.GetEntry("manifest.json") is not { Length: > 0 and <= 12_582_912 } entry) return false;
            using Stream data = entry.Open();
            using var manifest = JsonDocument.Parse(data);
            var root = manifest.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String &&
                format.GetString() == "interactive-document" &&
                root.TryGetProperty("mode", out var mode) && mode.ValueKind == JsonValueKind.String &&
                mode.GetString() == "fixed-layout";
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }
}
