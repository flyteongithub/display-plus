using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DisplayPlus.App.ViewModels;

namespace DisplayPlus.App.Views;

/// <summary>The arrangement canvas. Click to select a display, drag to move it.</summary>
public partial class LayoutView : UserControl
{
    private DisplayTileViewModel? _dragging;
    private Point _start;
    private double _startLeft;
    private double _startTop;
    private bool _moved;

    public LayoutView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Dispatcher.BeginInvoke(Refit, DispatcherPriority.Loaded);
    }

    private EditorViewModel? Editor => DataContext as EditorViewModel;

    private void Refit() => Editor?.Fit(CanvasHost.ActualWidth, CanvasHost.ActualHeight);

    private void CanvasHost_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    private void Tile_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Editor is not { } editor || sender is not FrameworkElement { DataContext: DisplayTileViewModel tile } element)
        {
            return;
        }

        _dragging = tile;
        _start = e.GetPosition(CanvasHost);
        _startLeft = tile.Left;
        _startTop = tile.Top;
        _moved = false;
        editor.BeginDrag(tile);
        element.CaptureMouse();
        e.Handled = true;
    }

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragging is null || Editor is not { } editor || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var offset = e.GetPosition(CanvasHost) - _start;
        if (!_moved && Math.Abs(offset.X) < 4 && Math.Abs(offset.Y) < 4)
        {
            return;
        }

        _moved = true;
        editor.DragTo(_dragging, _startLeft + offset.X, _startTop + offset.Y);
    }

    private void Tile_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement element)
        {
            element.ReleaseMouseCapture();
        }
    }

    // Fires on mouse up and also if something steals the mouse mid-drag, so finish here.
    private void Tile_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_dragging is { } tile)
        {
            _dragging = null;
            Editor?.EndDrag(tile, _moved);
        }
    }

    private void OffTile_Click(object sender, RoutedEventArgs e)
    {
        if (Editor is { } editor && sender is FrameworkElement { DataContext: DisplayTileViewModel tile })
        {
            editor.SelectedTile = tile;
        }
    }
}
