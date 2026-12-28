using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Tests;

/// <summary>Smoke test: the main window opens and draws without an archive.</summary>
public sealed class MainWindowTests
{
    [Fact]
    public async Task Opens_with_the_welcome_page_and_renders()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            () =>
            {
                using var main = new MainWindowViewModel(
                    Repo.Options,
                    Repo.Models,
                    new FakeDialogs()
                );
                var window = new MainWindow
                {
                    DataContext = main,
                    Width = 1200,
                    Height = 800,
                };
                window.Show();
                Ui.Settle();
                Assert.Equal("Musician Tax Assistant", window.Title);
                Assert.False(window.GetVisualDescendants().OfType<TabControl>().Single().IsVisible);
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t =>
                    t.IsEffectivelyVisible && t.Text == "Your documents, your computer"
                );
                Assert.False(main.ImportCommand.CanExecute(null));
                using var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.Equal(1200, frame!.PixelSize.Width);
                window.Close();
                return Task.CompletedTask;
            },
            CancellationToken.None
        );
    }

    [Fact]
    public async Task A_missing_archive_folder_choice_changes_nothing()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            async () =>
            {
                using var main = new MainWindowViewModel(
                    Repo.Options,
                    Repo.Models,
                    new FakeDialogs()
                );
                await main.OpenArchiveCommand.ExecuteAsync(null);
                Assert.False(main.IsArchiveOpen);
                Assert.Empty(main.Review.Queue);
            },
            CancellationToken.None
        );
    }
}
