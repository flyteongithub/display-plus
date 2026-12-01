using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DisplayPlus.App.Views;

public partial class EditorView : UserControl
{
    public EditorView() => InitializeComponent();

    // "More" style buttons open their menu on a normal click, lined up under the button.
    private void OpenMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    private void IconButton_Click(object sender, RoutedEventArgs e) => IconPopup.IsOpen = !IconPopup.IsOpen;

    private void IconChoice_Click(object sender, RoutedEventArgs e) => IconPopup.IsOpen = false;

    // Enter saves the name; the box only commits on losing focus otherwise.
    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape && sender is TextBox box)
        {
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            Keyboard.ClearFocus();
        }
    }
}
