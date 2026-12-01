using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DisplayPlus.App.Services;
using DisplayPlus.App.ViewModels;
using DisplayPlus.App.Views;

namespace DisplayPlus.App;

/// <summary>
/// "DisplayPlus.exe --render-to folder" runs the app on pretend hardware (a 1440p monitor and a
/// 4K TV), saves pictures of each screen in light and dark, then quits. CI uses this to check the
/// UI loads and to make the README screenshots. It never touches real displays.
/// </summary>
internal static class UiSnapshot
{
    public static async Task RunAsync(Application app, string folder)
    {
        Directory.CreateDirectory(folder);
        var settingsPath = Path.Combine(folder, "settings", "settings.json");
        if (File.Exists(settingsPath))
        {
            File.Delete(settingsPath);
        }

        try
        {
            GlyphSheet(Path.Combine(folder, "glyphs-1.png"), 0xE700, 0xE9FF);
            GlyphSheet(Path.Combine(folder, "glyphs-2.png"), 0xEA00, 0xEDFF);

            var host = App.CreateHost(demo: true, settingsPath);
            await host.StartAsync();

            foreach (var (theme, suffix) in new[] { (ThemeMode.Light, "light"), (ThemeMode.Dark, "dark") })
            {
                app.ThemeMode = theme;
                await RenderSet(app, host, folder, suffix);
            }

            app.Shutdown(0);
        }
        catch (Exception ex)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "error.txt"), ex.ToString());
            app.Shutdown(2);
        }
    }

    private static async Task RenderSet(Application app, AppHost host, string folder, string suffix)
    {
        // Start from monitor only, the way most people leave it.
        await host.ApplyProfileAsync(host.Settings.Profiles[0], fromShortcut: false);

        var main = new MainWindow(host, confirmKeep: null);
        app.MainWindow = main;
        main.Show();
        await Settle(main);
        await SaveAt(main, 1200, 800, Path.Combine(folder, $"live-{suffix}.png"));

        // A profile page, with the TV that's currently off.
        var tv = host.Settings.Profiles.First(p => p.Name == "TV") with
        {
            Audio = new Core.Models.AudioTarget("{0.0.0.00000000}.{demo-lg-tv}", "LG TV SSCR2 (AMD High Definition Audio Device)"),
        };
        host.UpsertProfile(tv);
        main.ViewModel.SelectProfile(tv.Id);
        await Settle(main);
        await SaveAt(main, 1200, 800, Path.Combine(folder, $"profile-{suffix}.png"));

        // Both on, which shows off the arrangement view best.
        main.ViewModel.Banner = "";
        var both = host.Settings.Profiles.First(p => p.Name == "Both");
        await host.ApplyProfileAsync(both, fromShortcut: false);
        main.ViewModel.SelectedItem = main.ViewModel.Live;
        await Settle(main);
        if (main.ViewModel.Editor is { } editor)
        {
            editor.SelectedTile = editor.CanvasTiles.LastOrDefault();
        }

        await Settle(main);
        await SaveAt(main, 1200, 800, Path.Combine(folder, $"both-{suffix}.png"));

        main.ViewModel.OpenSettings();
        await Settle(main);
        await SaveAt(main, 1200, 800, Path.Combine(folder, $"settings-{suffix}.png"));

        // The tray panel.
        var flyout = new TrayFlyout(new TrayViewModel(host, () => { }, () => { }, () => { }, () => { }));
        flyout.Show();
        await Settle(flyout);
        if (flyout.Content is FrameworkElement content)
        {
            Save(flyout, content, content.ActualWidth, content.ActualHeight, Path.Combine(folder, $"tray-{suffix}.png"), transparent: true);
        }

        flyout.Close();
        main.Close();
        await Settle(null);
    }

    // TEMPORARY: a sheet of icon font glyphs, to pick icons from.
    private static void GlyphSheet(string path, int first, int last)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 32, Background = Brushes.White };
        for (var code = first; code <= last; code++)
        {
            var cell = new System.Windows.Controls.StackPanel { Width = 52, Height = 48, Margin = new Thickness(1) };
            cell.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = char.ConvertFromUtf32(code),
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 22,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            cell.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = code.ToString("X4"),
                FontSize = 10,
                Foreground = Brushes.DimGray,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            grid.Children.Add(cell);
        }

        grid.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        grid.Arrange(new Rect(grid.DesiredSize));
        grid.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)grid.ActualWidth, (int)grid.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(grid);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    // Give WPF a moment to finish layout, data binding and rendering.
    private static async Task Settle(Window? window)
    {
        await Task.Delay(500);
        if (window is not null)
        {
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ApplicationIdle);
        }
    }

    // Windows won't let a window grow past the screen, and CI machines have small screens. So shrink
    // the content with a layout transform until a normal desktop size fits, which makes it lay out
    // exactly as it would at that size, then draw it back at full size.
    private static async Task SaveAt(Window window, double width, double height, string path)
    {
        if (window.Content is not FrameworkElement content)
        {
            return;
        }

        var available = new Size(content.ActualWidth, content.ActualHeight);
        var fit = Math.Min(1, Math.Min(available.Width / width, available.Height / height));
        content.LayoutTransform = new ScaleTransform(fit, fit);

        try
        {
            await Settle(window);
            Save(window, content, content.ActualWidth, content.ActualHeight, path, transparent: false);
        }
        finally
        {
            content.LayoutTransform = Transform.Identity;
            await Settle(window);
        }
    }

    private static void Save(Window window, FrameworkElement content, double width, double height, string path, bool transparent)
    {
        // Render at 1.5x so the pictures look sharp on high-DPI screens.
        const double scale = 1.5;

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (!transparent)
            {
                // The real window uses Mica, which a bitmap can't capture. Paint the plain colour instead.
                var dark = Application.Current.ThemeMode == ThemeMode.Dark;
                var background = window.Background is SolidColorBrush { Color.A: 255 } solid
                    ? solid
                    : new SolidColorBrush(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3));
                context.DrawRectangle(background, null, new Rect(0, 0, width, height));
            }

            // Map exactly the content's own area, so anything drawn outside it (shadows, tooltips)
            // can't shrink the picture.
            var brush = new VisualBrush(content)
            {
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, width, height),
            };
            context.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }

        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * scale),
            (int)Math.Ceiling(height * scale),
            96 * scale,
            96 * scale,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
