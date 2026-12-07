using System.Windows;

namespace Loyalty.Wpf.Views;

public partial class InputDialog : Window
{
    private readonly bool _isPassword;
    public string Value => _isPassword ? PasswordInput.Password : ValueInput.Text;

    public InputDialog(string message, string title, string initialValue, bool isPassword)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = message;
        _isPassword = isPassword;
        ValueInput.Text = initialValue;
        ValueInput.Visibility = isPassword ? Visibility.Collapsed : Visibility.Visible;
        PasswordInput.Visibility = isPassword ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) =>
        {
            if (_isPassword) PasswordInput.Focus();
            else { ValueInput.Focus(); ValueInput.SelectAll(); }
        };
    }

    private void Accept_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
