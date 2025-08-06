using System.Windows;
using System.Windows.Controls;

namespace KGD_GUI;

public static class PasswordPrompt
{
    public static string? Show(string title)
    {
        var w = new Window
        {
            Title = title,
            Width = 360,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };
        var grid = new Grid { Margin = new Thickness(12) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var tb = new PasswordBox { Margin = new Thickness(0, 8, 0, 8) };
        var ok = new Button { Content = "OK", Width = 80, HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
        ok.Click += (_, __) => w.DialogResult = true;

        grid.Children.Add(new TextBlock { Text = "Введите пароль:", Margin = new Thickness(0, 0, 0, 4) });
        Grid.SetRow(tb, 1); grid.Children.Add(tb);
        Grid.SetRow(ok, 2); grid.Children.Add(ok);

        w.Content = grid;
        return w.ShowDialog() == true ? tb.Password : null;
    }
}
