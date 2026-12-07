using System.Diagnostics;
using System.IO;
using System.Windows;
using Loyalty.Services;
using Loyalty.Wpf.Views;
using Serilog;
using Microsoft.Extensions.DependencyInjection;

namespace Loyalty.Wpf.Services;

public sealed class WpfUserInteraction : IUserInteraction
{
    public string? Prompt(string message, string title, string initialValue = "", bool isPassword = false)
    {
        var dialog = new InputDialog(message, title, initialValue, isPassword);
        if (Application.Current.MainWindow is { IsVisible: true } owner)
            dialog.Owner = owner;
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }

    public void Notify(string message, string title = "Касса лояльности") =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public bool Confirm(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    public CustomerInput? EditCustomer(Loyalty.Core.Models.Customer? customer = null)
    {
        var window=new CustomerEditor(customer){Owner=Application.Current.MainWindow};return window.ShowDialog()==true?window.Result:null;
    }
    public void OpenAuditLog()
    {
        string path = AuditLogger.LogFilePath;
        if (!File.Exists(path)) { Notify("Журнал старой версии не найден. Новые действия находятся в разделе «Журнал действий»."); return; }
        var start = new ProcessStartInfo("notepad.exe") { UseShellExecute = true }; start.ArgumentList.Add(path); Process.Start(start)?.Dispose();
    }
    public void OpenAdministration()
    {
        new AdminWindow { Owner = Application.Current.MainWindow }.ShowDialog();
    }
    public (decimal Purchase, decimal Points)? BonusOperation(bool redeem, CustomerSummary summary)
    {
        var window = new BonusDialog(redeem, summary) { Owner = Application.Current.MainWindow };
        return window.ShowDialog() == true ? window.Result : null;
    }
    public bool SwitchUser()
    {
        var access = App.Services.GetRequiredService<AccessService>(); access.Logout();
        return new LoginWindow(access, false) { Owner = Application.Current.MainWindow }.ShowDialog() == true;
    }
    public void OpenBackupFolder(string path)
    {
        var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        startInfo.ArgumentList.Add(path);
        Process.Start(startInfo)?.Dispose();
    }

    public void ReportError(Exception exception, string operation)
    {
        Log.Error(exception, "Ошибка: {Operation}", operation);
        MessageBox.Show($"Не удалось завершить действие: {operation}.\n\n{exception.Message}\n\n" +
            "Перед повтором начисления или списания проверьте историю операций.\n" +
            "Подробности: %LocalAppData%\\Loyalty\\Logs", "Ошибка",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
