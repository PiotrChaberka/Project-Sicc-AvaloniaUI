using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Project_SICC.ViewModels;
using System;

namespace Project_SICC.Views;

internal static class ModuleUi
{
    public static IBrush? Brush(string key) =>
        Application.Current?.TryFindResource(key, out var value) == true && value is IBrush brush ? brush : null;

    public static void Message(Border banner, TextBlock text, string message, string kind)
    {
        text.Text = message;
        banner.Background = Brush(kind + "SoftBrush");
        banner.BorderBrush = Brush(kind + "BorderBrush");
        banner.IsVisible = true;
    }

    public static void Status(Ellipse indicator, TextBlock status, string message, string kind)
    {
        indicator.Fill = Brush(kind + "Brush");
        status.Text = message;
    }

    public static bool Contains(string? value, string query) =>
        (value ?? "").Contains(query, StringComparison.OrdinalIgnoreCase);

    public static void Back(UserControl view)
    {
        if ((TopLevel.GetTopLevel(view) as Window)?.DataContext is MainWindowViewModel vm)
            vm.NavigateToContractors();
    }
}
