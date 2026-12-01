using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DisplayPlus.App.Services;

namespace DisplayPlus.App.Views;

/// <summary>
/// "Keep these display settings?" with a countdown, like Windows' own. If a change blanks the
/// screen, doing nothing puts it back.
/// </summary>
internal sealed class KeepChangesWindow : Window
{
    private const int Seconds = 15;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly TextBlock _countdown;
    private int _left = Seconds;

    private KeepChangesWindow()
    {
        Title = "Display+";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var heading = new TextBlock { Text = "Keep these display settings?" };
        heading.SetResourceReference(StyleProperty, "HeaderText");

        _countdown = new TextBlock { Margin = new Thickness(0, 8, 0, 24) };
        _countdown.SetResourceReference(StyleProperty, "CaptionText");

        var keep = new Button { Content = "Keep changes", IsDefault = true, MinWidth = 120, Margin = new Thickness(0, 0, 8, 0) };
        keep.SetResourceReference(StyleProperty, "AccentButtonStyle");
        keep.Click += (_, _) => Finish(true);

        var revert = new Button { Content = "Revert", IsCancel = true, MinWidth = 96 };
        revert.Click += (_, _) => Finish(false);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(keep);
        buttons.Children.Add(revert);

        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(heading);
        root.Children.Add(_countdown);
        root.Children.Add(buttons);
        Content = root;

        UpdateText();
        _timer.Tick += (_, _) =>
        {
            _left--;
            UpdateText();
            if (_left <= 0)
            {
                Finish(false);
            }
        };

        Loaded += (_, _) =>
        {
            // Show it on the main display, which is the one most likely to still be visible.
            WindowPlacement.Place(this, WindowPlacement.WorkArea(Native.PrimaryMonitor()), WindowPlacement.Anchor.Center, activate: true);
            _timer.Start();
        };
    }

    public bool Kept { get; private set; }

    public static Task<bool> AskAsync()
    {
        var window = new KeepChangesWindow();
        window.ShowDialog();
        return Task.FromResult(window.Kept);
    }

    private void UpdateText() =>
        _countdown.Text = $"Going back to the previous settings in {_left} second{(_left == 1 ? "" : "s")}.";

    private void Finish(bool keep)
    {
        _timer.Stop();
        Kept = keep;
        Close();
    }
}
