using System.Windows;
using Documentos.Viewer;

namespace Dinter.Unified;

internal sealed class DocumentRouter(bool showWindows = true)
{
    internal MainWindow? Current { get; private set; }

    internal async Task<bool> StartAsync(string[] arguments)
    {
        var window = new MainWindow { Title = "Dinter 2.0" };
        Current = window;
        Application.Current.MainWindow = window;
        if (showWindows) window.Show();
        return arguments is not [var path] || await window.OpenDocumentAsync(path);
    }
}
