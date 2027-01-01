using Avalonia;

namespace MusicianTax.Desktop;

internal static class Program
{
    /// <summary>The command line, for <see cref="App"/>.</summary>
    internal static IReadOnlyList<string> Arguments { get; private set; } = [];

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--self-test"])
        {
            return SelfTest.Run();
        }

        Arguments = args;
        InstallCrashHandlers();
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Privacy: never print crash details (messages and stack traces may contain file names
    /// or document text), and never abort (which can write a core dump).
    /// </summary>
    private static void InstallCrashHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Console.Error.WriteLine(
                $"Musician Tax Assistant stopped because of an internal error ({(e.ExceptionObject as Exception)?.GetType().Name ?? "unknown"})."
            );
            Console.Error.Flush();
            Environment.Exit(1);
        };
        TaskScheduler.UnobservedTaskException += (_, e) => e.SetObserved();
    }

    // Also used by the visual designer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .With(new X11PlatformOptions { WmClass = "MusicianTaxAssistant" });
}
