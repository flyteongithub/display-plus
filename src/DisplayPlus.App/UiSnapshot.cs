using System.IO;
using System.Windows;
using System.Windows.Controls;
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
            var host = App.CreateHost(demo: true, settingsPath);
            await host.StartAsync();
            host.SetStartupProfile(host.Settings.Profiles[0].Id);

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
        main.ViewModel.Banner = "";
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

        // The same page in a short window, to check it scrolls: the top, then scrolled to the end.
        await SaveSmall(main, Path.Combine(folder, $"profile-small-{suffix}.png"), Path.Combine(folder, $"profile-small-end-{suffix}.png"));

        // Both on, which shows off the arrangement view best.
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

        // Duplicate, to check the grouped tile.
        var duplicate = host.Settings.Profiles.First(p => p.Name == "Duplicate");
        await host.ApplyProfileAsync(duplicate, fromShortcut: false);
        main.ViewModel.SelectedItem = main.ViewModel.Live;
        await Settle(main);
        await SaveAt(main, 1200, 800, Path.Combine(folder, $"duplicate-{suffix}.png"));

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

    // Lays the window out at its smallest size (the same trick as SaveAt, the other way round),
    // saves it, scrolls the page to the end and saves it again.
    private static async Task SaveSmall(Window window, string top, string end)
    {
        if (window.Content is not FrameworkElement content)
        {
            return;
        }

        // The content area of a window at its minimum size, 980 x 500.
        const double width = 964;
        const double height = 460;
        content.LayoutTransform = new ScaleTransform(content.ActualWidth / width, content.ActualHeight / height);
        try
        {
            await Settle(window);
            Save(window, content, content.ActualWidth, content.ActualHeight, top, transparent: false);

            var page = Find<EditorView>(content);
            var scroller = page is null ? null : Find<ScrollViewer>(page);
            if (scroller is null)
            {
                throw new InvalidOperationException("The profile page has no scroller.");
            }

            scroller.ScrollToEnd();
            await Settle(window);
            Save(window, content, content.ActualWidth, content.ActualHeight, end, transparent: false);
            scroller.ScrollToHome();
        }
        finally
        {
            content.LayoutTransform = Transform.Identity;
            await Settle(window);
        }
    }

    private static T? Find<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
            {
                return found;
            }

            if (Find<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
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

            // A brush normally stretches everything the visual draws into the rectangle, and that
            // includes the hidden part of a page scrolled out of view, which squashes the picture.
            // So draw exactly the window's area, except for the tray panel, which has a shadow round it.
            // The brush sees the content where it sits in its parent, margin and layout transform
            // included, so the area is worked out there too.
            var brush = new VisualBrush(content);
            if (!transparent && VisualTreeHelper.GetParent(content) is Visual parent)
            {
                brush.ViewboxUnits = BrushMappingMode.Absolute;
                brush.Viewbox = content.TransformToAncestor(parent).TransformBounds(new Rect(0, 0, width, height));
            }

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
