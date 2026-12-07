using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Loyalty.Core.Models;
using Loyalty.Services;
using Loyalty.Wpf.Services;

namespace Loyalty.Wpf.ViewModels;
public partial class AdminViewModel(SettingsService settings, AccessService access, BackupService backups, IUserInteraction ui, MarketingService marketing, AnalyticsService analytics, StoreProfileService profiles, BrandingService branding, LoyaltyOperationService operations, CustomerService customerService, TimeProvider clock) : ObservableObject
{
    [ObservableProperty] private string earnPercent = "3";
    [ObservableProperty] private string redeemPercent = "100";
    [ObservableProperty] private string expiryDays = "90";
    [ObservableProperty] private bool unlimited = true;
    [ObservableProperty] private string offsetHours = "5";
    [ObservableProperty] private string examplePurchase = "10000";
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private ObservableCollection<SettingsChange> changes = new();
    [ObservableProperty] private ObservableCollection<AuditEntry> audit = new();
    [ObservableProperty] private ObservableCollection<Employee> users = new();
    [ObservableProperty] private Employee? selectedUser;
    [ObservableProperty] private string login = "";
    [ObservableProperty] private bool userAdmin;
    [ObservableProperty] private bool userActive = true;
    [ObservableProperty] private bool allowEarn = true;
    [ObservableProperty] private bool allowRedeem = true;
    [ObservableProperty] private bool allowRegister = true;
    public string BackupDirectory => System.IO.Path.Combine(App.DataDirectory, "Backups");
    public string Preview {
        get {
            if (!BonusDialogViewModel.TryNumber(ExamplePurchase, out var amount) || !BonusDialogViewModel.TryNumber(EarnPercent, out var earn) || !BonusDialogViewModel.TryNumber(RedeemPercent, out var redeem)) return "Введите корректные числа.";
            try { return $"Начислится: {LoyaltyCalculationService.CalculateEarnAmount(amount, earn):N0} бонусов\nМожно списать: до {LoyaltyCalculationService.RedemptionLimit(amount, redeem, decimal.MaxValue):N0} бонусов при достаточном балансе"; }
            catch (ArgumentException ex) { return ex.Message; }
        }
    }
    partial void OnEarnPercentChanged(string value) => OnPropertyChanged(nameof(Preview));
    partial void OnRedeemPercentChanged(string value) => OnPropertyChanged(nameof(Preview));
    partial void OnExamplePurchaseChanged(string value) => OnPropertyChanged(nameof(Preview));
    partial void OnSelectedUserChanged(Employee? value)
    {
        Login = value?.Login ?? ""; UserAdmin = value?.IsAdmin ?? false; UserActive = value?.IsActive ?? true;
        AllowEarn = value?.CanEarn ?? true; AllowRedeem = value?.CanRedeem ?? true; AllowRegister = value?.CanRegister ?? true;
    }
    public async Task LoadAsync() => await Run(async () => {
        var rule = await settings.GetAsync(); EarnPercent = rule.EarnPercent.ToString(); RedeemPercent = rule.MaxRedeemPercent.ToString(); Unlimited = rule.ExpirationDays is null;
        ExpiryDays = (rule.ExpirationDays ?? 90).ToString(); OffsetHours = (rule.UtcOffsetMinutes / 60m).ToString();
        Changes = new(await settings.HistoryAsync()); Audit = new(await settings.AuditAsync()); Users = new(await access.ListAsync());
        await LoadVersion12Async();
    });
    [RelayCommand] private async Task SaveRulesAsync() => await Run(async () => {
        if (!BonusDialogViewModel.TryNumber(EarnPercent, out var earn) || !BonusDialogViewModel.TryNumber(RedeemPercent, out var redeem) || !BonusDialogViewModel.TryNumber(OffsetHours, out var zone) || zone * 60 != decimal.Truncate(zone * 60)) throw new ArgumentException("Проверьте проценты и часовой пояс.");
        int? days = null; if (!Unlimited) { if (!int.TryParse(ExpiryDays, out int parsed)) throw new ArgumentException("Укажите целое число дней."); days = parsed; }
        if (!ui.Confirm("Новые правила применятся только к новым операциям. Проценты и сроки старых начислений не изменятся. Перед сохранением будет создана резервная копия.", "Сохранить правила?")) return;
        await settings.SaveAsync(earn, redeem, days, checked((int)(zone * 60))); Changes = new(await settings.HistoryAsync()); Status = "Настройки сохранены. Старые начисления не изменены.";
    });
    [RelayCommand] private async Task OpenLegacyLogAsync() => await Run(async () => { await settings.AuditAsync(); ui.OpenAuditLog(); });
    [RelayCommand] private void NewUser() { SelectedUser = null; Login = ""; UserAdmin = false; UserActive = AllowEarn = AllowRedeem = AllowRegister = true; }
    public async Task SaveUserAsync(string password) => await Run(async () => {
        await access.SaveUserAsync(SelectedUser?.Id, Login, password, UserAdmin, UserActive, AllowEarn, AllowRedeem, AllowRegister);
        Users = new(await access.ListAsync()); Audit = new(await settings.AuditAsync()); Status = "Учётная запись сохранена.";
    });
    [RelayCommand] private async Task CreateBackupAsync() => await Run(async () => {
        string path = await backups.CreateBackupAsync(BackupDirectory); Status = "Копия проверена: " + path; ui.Notify(Status); ui.OpenBackupFolder(BackupDirectory);
    });
    public async Task<bool> RestoreAsync(string path)
    {
        bool success = false; await Run(async () => {
            if (!ui.Confirm("Текущие данные будут заменены выбранной копией. Более поздние операции исчезнут из рабочей базы, но сохранятся в аварийной копии. После восстановления программа закроется. Продолжить?", "Восстановление базы")) return;
            string emergency = await backups.RestoreAsync(path, System.IO.Path.Combine(App.DataDirectory, "loyalty.db"));
            ui.Notify("База восстановлена. Перезапустите программу.\nАварийная копия: " + emergency); success = true;
        }); return success;
    }
    private async Task Run(Func<Task> action)
    {
        if (IsBusy) return; IsBusy = true; Status = "Выполняется операция…";
        try { await action(); } catch (Exception ex) { Status = ex.Message; ui.ReportError(ex, "Панель администратора"); } finally { IsBusy = false; if(Status=="Выполняется операция…")Status="Готово."; }
    }
}
