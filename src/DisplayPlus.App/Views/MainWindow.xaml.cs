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

        // Don't open bigger than the screen on small laptops. The minimum size gives way too, or it
        // would win and push the bottom of the window off the screen. The pages scroll instead.
        var area = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, area.Width);
        MinHeight = Math.Min(MinHeight, area.Height);
        Width = Math.Min(Width, area.Width * 0.94);
        Height = Math.Min(Height, area.Height * 0.94);

        ViewModel = new MainViewModel(host, confirmKeep);
        DataContext = ViewModel;
        Closed += (_, _) => ViewModel.Dispose();
    }

    internal MainViewModel ViewModel { get; }

    private void Identify_Click(object sender, RoutedEventArgs e) => OverlayWindow.Identify(_host.Snapshot);
}
