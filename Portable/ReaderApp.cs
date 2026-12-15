using Avalonia;
using Documentos;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Dinter.Portable;

public class ReaderApp : Application
{
    private ReaderWorkspace? _workspace;

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Resources["SystemAccentColor"] = Color.Parse("#00634A");
        Styles.Add(new FluentTheme());
        var button = new Style(x => x.OfType<Button>().Class("reader"));
        button.Setters.Add(new Setter(Button.CornerRadiusProperty, new CornerRadius(12)));
        button.Setters.Add(new Setter(Button.PaddingProperty, new Thickness(14, 8)));
        button.Setters.Add(new Setter(Button.MinHeightProperty, 38d));
        button.Setters.Add(new Setter(Button.BackgroundProperty, Brush.Parse("#FFFFFF")));
        button.Setters.Add(new Setter(Button.BorderBrushProperty, Brush.Parse("#D5E0DB")));
        button.Setters.Add(new Setter(Button.BorderThicknessProperty, new Thickness(1)));
        button.Setters.Add(new Setter(Button.ForegroundProperty, Brush.Parse("#00634A")));
        button.Setters.Add(new Setter(Button.FontWeightProperty, FontWeight.SemiBold));
        button.Setters.Add(new Setter(Button.FontFamilyProperty, new FontFamily("Arial, DejaVu Sans, sans-serif")));
        Styles.Add(button);
        var primary = new Style(x => x.OfType<Button>().Class("reader").Class("primary"));
        primary.Setters.Add(new Setter(Button.BackgroundProperty, Brush.Parse("#F5C568")));
        primary.Setters.Add(new Setter(Button.BorderBrushProperty, Brush.Parse("#F5C568")));
        primary.Setters.Add(new Setter(Button.ForegroundProperty, Brush.Parse("#17352E")));
        Styles.Add(primary);
        var pressed = new Style(x => x.OfType<Button>().Class("reader").Class(":pressed"));
        pressed.Setters.Add(new Setter(Button.OpacityProperty, .74d));
        Styles.Add(pressed);
    }

    protected virtual ReaderView CreateReaderView() => new();
    protected virtual IAuthoringKeyStore? CreateAuthoringKeyStore() => null;
    protected virtual Func<string, Task<bool>>? CreateDocumentExporter() => null;

    protected Control? WorkspaceView => _workspace;

    protected Task OpenDocumentInSingleViewAsync(string path) => _workspace?.OpenPathAsync(path) ?? Task.CompletedTask;
    protected void VerifyEditor(string path) =>
        (_workspace ?? throw new InvalidOperationException("The reader workspace has not loaded.")).VerifyEditor(path);

    public override void OnFrameworkInitializationCompleted()
    {
        var view = _workspace = new ReaderWorkspace(CreateReaderView, CreateAuthoringKeyStore(), CreateDocumentExporter());
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window
            {
                Title = "Dinter", Width = 1080, Height = 820, MinWidth = 390, MinHeight = 450, Content = view
            };
            using Stream? icon = typeof(ReaderApp).Assembly.GetManifestResourceStream("Dinter.Icon.png");
            if (icon is not null) window.Icon = new WindowIcon(icon);
            window.Closed += (_, _) => view.Dispose();
            if (desktop.Args is ["--verify-editor", var destination])
            {
                window.ShowActivated = false;
                window.ShowInTaskbar = false;
                window.Opacity = 0;
                window.Opened += async (_, _) =>
                {
                    // Closing during Window.Show() would stop the lifetime before its dispatcher starts.
                    await Task.Delay(150);
                    try { VerifyEditor(destination); desktop.Shutdown(); }
                    catch (Exception error) { Console.Error.WriteLine(error); desktop.Shutdown(1); }
                };
            }
            else if (desktop.Args is { Length: > 0 } paths)
                window.Opened += async (_, _) =>
                {
                    foreach (string path in paths.Where(DocumentDelivery.CanOpen))
                        await view.OpenPathAsync(path);
                };
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime mobile)
            mobile.MainView = view;

        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activation)
            activation.Activated += async (_, args) =>
            {
                if (args is FileActivatedEventArgs files)
                    foreach (var file in files.Files.OfType<Avalonia.Platform.Storage.IStorageFile>())
                        await view.OpenFileAsync(file);
            };
        base.OnFrameworkInitializationCompleted();
    }
}
