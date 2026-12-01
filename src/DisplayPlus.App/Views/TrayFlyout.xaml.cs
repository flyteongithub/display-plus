using System.Windows;
using System.Windows.Input;
using DisplayPlus.App.ViewModels;

namespace DisplayPlus.App.Views;

/// <summary>Opens from the tray icon. Closes when you click anywhere else or press Esc.</summary>
public partial class TrayFlyout : Window
{
    internal TrayFlyout(TrayViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Deactivated += (_, _) => HideFlyout();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                HideFlyout();
            }
        };
    }

    internal TrayViewModel ViewModel { get; }

    /// <summary>When it last hid. A click on the tray icon hides it first, then toggles it.</summary>
    public DateTime HiddenAt { get; private set; }

    public void HideFlyout()
    {
        if (IsVisible)
        {
            Hide();
            HiddenAt = DateTime.UtcNow;
        }
    }
}
