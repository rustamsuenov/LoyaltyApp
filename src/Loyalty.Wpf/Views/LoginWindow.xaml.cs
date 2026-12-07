using System.Windows;
using Loyalty.Services;
namespace Loyalty.Wpf.Views;
public partial class LoginWindow : Window
{
    private readonly AccessService access; private readonly bool setup;
    public LoginWindow(AccessService access, bool setup)
    {
        InitializeComponent(); this.access = access; this.setup = setup;
        Heading.Text = setup ? "Создайте администратора" : "Вход в LoyaltyApp";
        Hint.Text = setup ? "Первый запуск. Владелец задаёт собственные логин и пароль (от 10 символов). Универсального пароля нет. Сохраните пароль в надёжном месте." : "Используйте личную учётную запись. Все бонусные операции сохраняют имя сотрудника.";
        RepeatPanel.Visibility = setup ? Visibility.Visible : Visibility.Collapsed; Loaded += (_, _) => Login.Focus();
    }
    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        Submit.IsEnabled = false;
        try {
            if (setup) { if (Password.Password != Repeat.Password) throw new ArgumentException("Пароли не совпадают."); await access.BootstrapAsync(Login.Text, Password.Password); }
            await access.LoginAsync(Login.Text, Password.Password); DialogResult = true;
        } catch (Exception ex) { Error.Text = ex.Message; } finally { Submit.IsEnabled = true; }
    }
}
