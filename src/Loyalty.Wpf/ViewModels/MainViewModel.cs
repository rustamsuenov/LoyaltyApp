using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Loyalty.Core.Models;
using Loyalty.Core.Enums;
using Loyalty.Data;
using Loyalty.Services;
using Loyalty.Wpf.Services;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Wpf.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IDbContextFactory<LoyaltyDbContext> factory;
    private readonly LoyaltyOperationService operations;
    private readonly CustomerService customerService;
    private readonly AccessService access;
    private readonly IUserInteraction ui;
    private int searchVersion, cardVersion;
    [ObservableProperty] private string status = "Готово к работе";
    [ObservableProperty] private string birthdayText = "";
    [ObservableProperty] private string activityHint = "";
    [ObservableProperty] private string historyFilter = "Все";
    public string[] HistoryFilters { get; } = ["Все", "Начисления", "Списания", "Подарки", "Сгорания", "Отмены", "Корректировки"];
    partial void OnHistoryFilterChanged(string value) => _ = LoadCardAsync();
    [ObservableProperty] private string searchQuery = "";
    [ObservableProperty] private Customer? selectedCustomer;
    [ObservableProperty] private ObservableCollection<Customer> customers = new();
    [ObservableProperty] private ObservableCollection<HistoryRow> recentTransactions = new();
    [ObservableProperty] private HistoryRow? selectedTransaction;
    [ObservableProperty] private decimal availableBalance;
    [ObservableProperty] private string expiryHint = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool showInactive;
    public bool IsAdmin => access.IsAdmin;
    public string CurrentEmployee => $"{access.CurrentName} · {(IsAdmin ? "Администратор" : "Кассир")}";
    public bool CanOperate => !IsBusy && SelectedCustomer is { IsActive: true };
    public MainViewModel(IDbContextFactory<LoyaltyDbContext> factory, LoyaltyOperationService operations, CustomerService customerService, AccessService access, IUserInteraction ui)
    {
        this.factory = factory; this.operations = operations; this.customerService = customerService; this.access = access; this.ui = ui;
    }
    partial void OnSearchQueryChanged(string value) { SelectedCustomer = null; Customers.Clear(); _ = SearchCustomersAsync(); }
    partial void OnShowInactiveChanged(bool value) => _ = SearchCustomersAsync();
    partial void OnSelectedCustomerChanged(Customer? value) { OnPropertyChanged(nameof(CanOperate)); _ = LoadCardAsync(); }
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanOperate));
    public async Task SearchCustomersAsync()
    {
        int version = ++searchVersion;
        try {
            await Task.Delay(150);
            if (version != searchVersion) return;
            var list = await customerService.SearchAsync(SearchQuery, ShowInactive && IsAdmin);
            if (version != searchVersion) return;
            int? old = SelectedCustomer?.Id; Customers = new(list);
            SelectedCustomer = Customers.FirstOrDefault(x => x.Id == old) ?? Customers.FirstOrDefault();
        } catch (Exception ex) { if (version == searchVersion) ui.ReportError(ex, "Поиск клиентов"); }
    }
    public async Task LoadCardAsync()
    {
        int version = ++cardVersion; int? id = SelectedCustomer?.Id;
        if (id is null) { AvailableBalance = 0; ExpiryHint = ""; BirthdayText = ""; ActivityHint = ""; RecentTransactions.Clear(); return; }
        try {
            var summary = await operations.GetSummaryAsync(id.Value);
            TransactionType? type=HistoryFilter switch {"Начисления"=>TransactionType.Earn,"Списания"=>TransactionType.Redeem,"Сгорания"=>TransactionType.Expiration,"Отмены"=>TransactionType.Cancellation,"Корректировки"=>TransactionType.Correction,_=>null};
            var history = await customerService.HistoryAsync(id.Value,type,HistoryFilter=="Подарки");
            if (version != cardVersion) return;
            AvailableBalance = summary.Customer.BonusBalance;
            BirthdayText=summary.Customer.BirthDay is null?"День рождения не указан":$"День рождения: {summary.Customer.BirthDay:00}.{summary.Customer.BirthMonth:00}"+(summary.Customer.BirthYear is null?"":$".{summary.Customer.BirthYear}");
            ActivityHint=!summary.Customer.IsActive?"Клиент отключён":summary.LastPurchaseActivityUtc is null?"Операций по покупкам пока нет":$"Последняя бонусная активность по покупке: {ShopCalendar.Local(summary.LastPurchaseActivityUtc.Value,summary.Settings.UtcOffsetMinutes):dd.MM.yyyy}";
            ExpiryHint = summary.NextExpiryUtc is null ? "Бонусы бессрочные или доступных партий нет" : $"В ближайшие 7 дней сгорит: {summary.ExpiringSoon:N0} • Ближайшее сгорание: {ShopCalendar.Local(summary.NextExpiryUtc.Value, summary.Settings.UtcOffsetMinutes):dd.MM.yyyy HH:mm}";
            RecentTransactions = new(history.Select(x => new HistoryRow(x.Id, ShopCalendar.Local(x.Timestamp, summary.Settings.UtcOffsetMinutes), x.Comment ?? "Бонусная операция", x.Amount, x.BalanceAfter, x.Actor ?? "До версии 1.1")));
        } catch (Exception ex) { if (version == cardVersion) ui.ReportError(ex, "Карточка клиента"); }
    }
    [RelayCommand] public Task EarnPointsAsync() => ExecuteAsync(() => BonusAsync(false), "Начисление бонусов");
    [RelayCommand] public Task RedeemPointsAsync() => ExecuteAsync(() => BonusAsync(true), "Списание бонусов");
    private async Task BonusAsync(bool redeem)
    {
        if (SelectedCustomer is not { IsActive: true } customer) return;
        var summary = await operations.GetSummaryAsync(customer.Id);
        var input = ui.BonusOperation(redeem, summary); if (input is null) return;
        string key = Guid.NewGuid().ToString("N");
        // Один ключ на подтверждённое действие; интерфейс блокирует повторные F2/F3 до завершения.
        if (redeem) await operations.RedeemBonusesAsync(customer.Id, input.Value.Points, input.Value.Purchase, key);
        else await operations.EarnBonusesAsync(customer.Id, input.Value.Purchase, key, expectedOffer: summary.Offer?.OfferKey);
        Status=redeem?$"Списано {input.Value.Points:N0}. Операция сохранена.":"Бонусы начислены. Операция сохранена.";
        await LoadCardAsync();
    }
    [RelayCommand] public Task AddCustomerAsync() => ExecuteAsync(async () => {
        var input=ui.EditCustomer();if(input is null)return;
        var customer=await customerService.AddAsync(input.Name,input.Phone,input.BirthDay,input.BirthMonth,input.BirthYear,input.Note);
        SearchQuery=customer.PhoneNumber;await SearchCustomersAsync();Status="Клиент зарегистрирован. Приветственный подарок начислен, если включён владельцем.";
    }, "Добавление клиента");
    [RelayCommand] public Task EditCustomerAsync() => ExecuteAsync(async()=>{
        if(SelectedCustomer is not {} c)return;var input=ui.EditCustomer(c);if(input is null)return;
        await customerService.UpdateAsync(c.Id,input.Name,input.Phone,input.Note,input.BirthDay,input.BirthMonth,input.BirthYear);
        SearchQuery=input.Phone;await SearchCustomersAsync();Status="Карточка клиента сохранена.";
    },"Изменение клиента");
    [RelayCommand] public Task DeleteCustomerAsync() => ExecuteAsync(async () => {
        if (SelectedCustomer is not { } customer) return;
        bool active = !customer.IsActive;
        if (!ui.Confirm($"{(active ? "Активировать" : "Деактивировать")} клиента «{customer.Name}»? Баланс и история сохранятся.", "Состояние клиента")) return;
        await customerService.SetActiveAsync(customer.Id, active); await SearchCustomersAsync();
    }, "Состояние клиента");
    [RelayCommand] public Task CorrectAsync() => ExecuteAsync(async () => {
        if (SelectedCustomer is not { } customer) return;
        string? raw = ui.Prompt("Изменение бонусов: положительное или отрицательное целое число", "Корректировка"); if (raw is null) return;
        if (!BonusDialogViewModel.TryNumber(raw, out decimal amount)) throw new ArgumentException("Некорректное число.");
        string? reason = ui.Prompt("Обязательная причина корректировки", "Корректировка"); if (reason is null) return;
        if (!ui.Confirm($"Изменить баланс на {amount:+0;-0;0} бонусов?", "Подтверждение")) return;
        await operations.CorrectAsync(customer.Id, amount, Guid.NewGuid().ToString("N"), reason); await LoadCardAsync();
    }, "Корректировка");
    [RelayCommand] public Task CancelTransactionAsync() => ExecuteAsync(async () => {
        if (SelectedTransaction is null) { ui.Notify("Выберите строку истории."); return; }
        string? reason = ui.Prompt("Причина отмены выбранной операции", "Отмена операции"); if (reason is null) return;
        if (!ui.Confirm($"Отменить операцию #{SelectedTransaction.Id}? Возвращённые бонусы сохраняют первоначальный срок.", "Подтверждение отмены")) return;
        await operations.CancelTransactionAsync(SelectedTransaction.Id, reason, Guid.NewGuid().ToString("N")); await LoadCardAsync();
    }, "Отмена операции");
    [RelayCommand] public Task OpenAdministrationAsync() => ExecuteAsync(async () => {
        await using (var db = await factory.CreateDbContextAsync()) await access.RequireAsync(db, true);
        ui.OpenAdministration(); if (!string.IsNullOrEmpty(access.CurrentName)) await LoadCardAsync();
    }, "Панель администратора");
    [RelayCommand] public Task SwitchUserAsync() => ExecuteAsync(async () => {
        if (!ui.SwitchUser()) { ui.Notify("Для продолжения нужен вход. Завершите программу или войдите через «Сменить сотрудника»."); }
        ShowInactive = false; SelectedCustomer = null; Customers.Clear(); OnPropertyChanged(nameof(IsAdmin)); OnPropertyChanged(nameof(CurrentEmployee));
        if (!string.IsNullOrEmpty(access.CurrentName)) await SearchCustomersAsync();
    }, "Смена сотрудника");
    private async Task ExecuteAsync(Func<Task> action, string operation)
    {
        if (IsBusy) return; IsBusy = true;
        try { await action(); } catch (Exception ex) { Status="Операция не завершена: "+ex.Message; ui.ReportError(ex, operation); } finally { IsBusy = false; }
    }
}
public sealed record HistoryRow(long Id, DateTime Time, string Description, decimal Amount, decimal Balance, string Actor);
