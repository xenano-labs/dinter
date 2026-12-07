using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Dinter.Portable;

public sealed class ReaderApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var view = new ReaderView();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window
            {
                Title = "Dinter", Width = 1080, Height = 820, MinWidth = 390, MinHeight = 450, Content = view
            };
            using Stream? icon = System.Reflection.Assembly.GetEntryAssembly()?.GetManifestResourceStream("Dinter.Icon.png");
            if (icon is not null) window.Icon = new WindowIcon(icon);
            window.Closed += (_, _) => view.Dispose();
            if (desktop.Args?.FirstOrDefault(path => path.EndsWith(".dinter", StringComparison.OrdinalIgnoreCase)) is { } path)
                window.Opened += async (_, _) => await view.OpenPathAsync(path);
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime mobile)
            mobile.MainView = view;

        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activation)
            activation.Activated += async (_, args) =>
            {
                if (args is FileActivatedEventArgs files && files.Files.OfType<Avalonia.Platform.Storage.IStorageFile>().FirstOrDefault() is { } file)
                    await view.OpenFileAsync(file);
            };
        base.OnFrameworkInitializationCompleted();
    }
}
