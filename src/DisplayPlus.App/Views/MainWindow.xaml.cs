using System.Windows;
using DisplayPlus.App.Services;
using DisplayPlus.App.ViewModels;

namespace DisplayPlus.App.Views;

public partial class MainWindow : Window
{
    private readonly AppHost _host;

    internal MainWindow(AppHost host, Func<Task<bool>>? confirmKeep)
    {
        InitializeComponent();
        _host = host;

        // Don't open bigger than the screen on small laptops.
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width * 0.94);
        Height = Math.Min(Height, area.Height * 0.94);

        ViewModel = new MainViewModel(host, confirmKeep);
        DataContext = ViewModel;
        Closed += (_, _) => ViewModel.Dispose();
    }

    internal MainViewModel ViewModel { get; }

    private void Identify_Click(object sender, RoutedEventArgs e) => OverlayWindow.Identify(_host.Snapshot);
}
