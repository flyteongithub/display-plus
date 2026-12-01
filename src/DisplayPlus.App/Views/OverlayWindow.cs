using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Models;

namespace DisplayPlus.App.Views;

/// <summary>
/// Click-through pop-ups drawn on top of everything: the "switched to TV" note and the big
/// numbers from Identify. They never take focus.
/// </summary>
internal sealed class OverlayWindow : Window
{
    private static OverlayWindow? _switchNote;
    private static readonly List<OverlayWindow> Numbers = [];

    private OverlayWindow(UIElement content)
    {
        Style = null;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "Display+";
        Content = content;
        SourceInitialized += (_, _) => MakeClickThrough();
    }

    /// <summary>A small pill near the bottom of the main display, for a moment.</summary>
    public static void ShowSwitch(string glyph, string title, string? detail, bool problem)
    {
        _switchNote?.Close();

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrWhiteSpace(detail))
        {
            text.Children.Add(new TextBlock { Text = detail, FontSize = 12, Opacity = 0.75, MaxWidth = 420, TextWrapping = TextWrapping.Wrap });
        }

        var icon = new TextBlock
        {
            Text = problem ? "\uE7BA" : glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 22,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 0),
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, problem ? "SystemFillColorCautionBrush" : "AccentTextFillColorPrimaryBrush");

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(text);

        var window = new OverlayWindow(Card(row, new Thickness(20, 14, 24, 14), radius: 12));
        _switchNote = window;
        WindowPlacement.Place(window, WindowPlacement.WorkArea(Native.PrimaryMonitor()), WindowPlacement.Anchor.BottomCenter, activate: false);
        window.FadeIn();
        window.CloseAfter(TimeSpan.FromSeconds(problem ? 4 : 1.8));
    }

    /// <summary>A big number in the middle of each display that's on, matching the numbers in the app.</summary>
    public static void Identify(DisplaySnapshot snapshot)
    {
        foreach (var old in Numbers.ToList())
        {
            old.Close();
        }

        Numbers.Clear();
        var number = 1;
        foreach (var display in snapshot.Active)
        {
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = number++.ToString(),
                FontSize = 96,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            stack.Children.Add(new TextBlock { Text = display.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            if (display.CurrentMode is { } mode)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = $"{mode.ResolutionText} · {mode.RefreshText}{(display.IsPrimary ? " · Main display" : "")}",
                    FontSize = 12,
                    Opacity = 0.75,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2, 0, 0),
                });
            }

            var window = new OverlayWindow(Card(stack, new Thickness(40, 20, 40, 24), radius: 16));
            Numbers.Add(window);
            WindowPlacement.Place(window, display.Bounds, WindowPlacement.Anchor.Center, activate: false);
            window.FadeIn();
            window.CloseAfter(TimeSpan.FromSeconds(3));
        }
    }

    private static Border Card(UIElement child, Thickness padding, double radius)
    {
        var card = new Border
        {
            Child = child,
            Padding = padding,
            Margin = new Thickness(16),
            CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.3 },
        };

        card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "SurfaceStrokeColorFlyoutBrush");
        card.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorPrimaryBrush");
        return card;
    }

    private void FadeIn()
    {
        Opacity = 0;
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
    }

    private void CloseAfter(TimeSpan delay)
    {
        var timer = new DispatcherTimer { Interval = delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
            fade.Completed += (_, _) => Close();
            BeginAnimation(OpacityProperty, fade);
        };
        timer.Start();
    }

    private void MakeClickThrough()
    {
        const int GWL_EXSTYLE = -20;
        const long WS_EX_TRANSPARENT = 0x20;
        const long WS_EX_TOOLWINDOW = 0x80;
        const long WS_EX_NOACTIVATE = 0x08000000;

        var hwnd = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
    }
}
