using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var options = DesktopOptions.Parse(
                Program.Arguments,
                ModelPaths.ApplicationSearchDirs(Directory.GetCurrentDirectory())
            );
            var models = new ModelSource(options.Models);
            var window = new MainWindow();
            var settings = new SettingsStore(options.SettingsFile ?? SettingsStore.DefaultPath());
            var main = new MainWindowViewModel(
                options,
                models,
                new DialogService(window),
                settings
            );
            window.DataContext = main;
            desktop.MainWindow = window;

            // An error in an event handler must neither crash the program nor print details.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                var error = e.Exception;
                main.Report(() => MainWindowViewModel.Describe(error));
            };
            desktop.Exit += (_, _) =>
            {
                main.Dispose();
                models.Dispose();
            };
            if (options.Archive is { } archive)
            {
                _ = main.OpenAsync(archive);
            }
            else if (models.Available)
            {
                // Start loading the models while the user picks an archive.
                _ = models.GetAsync();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
