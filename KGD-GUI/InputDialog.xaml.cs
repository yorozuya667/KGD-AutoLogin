using System.Windows;

namespace KGD_GUI;
public partial class InputDialog : Window
{
    public string TitleText { set => Title = value; }
    public string Prompt { get; set; } = "";
    public string? Result { get; private set; }

    public InputDialog(string title, string prompt, string? initial = "")
    {
        InitializeComponent();
        Title = title; Prompt = prompt;
        DataContext = this;
        Loaded += (_, __) => { Text.Text = initial ?? ""; Text.SelectAll(); Text.Focus(); };
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = Text.Text?.Trim();
        DialogResult = true;
    }

    public static string? Show(Window owner, string title, string prompt, string? initial = "")
    {
        var dlg = new InputDialog(title, prompt, initial) { Owner = owner };
        return dlg.ShowDialog() == true ? dlg.Result : null;
    }
}
