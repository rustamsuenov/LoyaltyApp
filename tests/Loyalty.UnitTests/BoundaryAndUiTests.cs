using Loyalty.Core.Enums;
using Loyalty.Data;
using Loyalty.Services;
using Loyalty.Wpf.Services;
using Loyalty.Wpf.ViewModels;
using Microsoft.EntityFrameworkCore;

#pragma warning disable xUnit1051
namespace Loyalty.UnitTests;
public sealed class BoundaryAndUiTests
{
    [Fact] public async Task ExpiredLotDoesNotBlockSpendingUnlimitedLot()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        await s.Settings.SaveAsync(10, 100, 1, 300); await s.Operations.EarnBonusesAsync(id, 1000, TestStore.Key());
        await s.Settings.SaveAsync(10, 100, null, 300); await s.Operations.EarnBonusesAsync(id, 2000, TestStore.Key());
        s.Clock.Now = s.Clock.Now.AddDays(1);
        await s.Operations.RedeemBonusesAsync(id, 150, 1000, TestStore.Key());
        Assert.Equal(50, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance); await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public async Task TwoIdenticalRequestsAndRestartOnlyDebitOnce()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer(); await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key());
        string key = TestStore.Key();
        var results = await Task.WhenAll(s.Operations.RedeemBonusesAsync(id, 100, 1000, key), s.Operations.RedeemBonusesAsync(id, 100, 1000, key)); Assert.Equal(results[0].Id, results[1].Id);
        var restarted = new LoyaltyOperationService(s, s.Gate, s.Access, s.Clock); Assert.Equal(results[0].Id, (await restarted.RedeemBonusesAsync(id,100,1000,key)).Id);
        Assert.Equal(200, (await restarted.GetSummaryAsync(id)).Customer.BonusBalance);
    }
    [Fact] public async Task ExactMidnightAndIndependentLots()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        await s.Settings.SaveAsync(10, 100, 30, 300); await s.Operations.EarnBonusesAsync(id, 1000, TestStore.Key());
        var expiry = ShopCalendar.Expiration(s.Clock.Now.UtcDateTime, 30, 300)!.Value;
        s.Clock.Now = s.Clock.Now.AddDays(1); await s.Operations.EarnBonusesAsync(id, 2000, TestStore.Key());
        s.Clock.Now = new DateTimeOffset(expiry.AddTicks(-1)); Assert.Equal(300,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        s.Clock.Now = new DateTimeOffset(expiry); Assert.Equal(200,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        Assert.Equal(200,(await s.Operations.GetSummaryAsync(id)).ExpiringSoon);
    }
    [Fact] public async Task DisabledAccountAndLockout()
    {
        await using var s = new TestStore(); await s.InitializeAsync();
        await s.Access.SaveUserAsync(null,"Кассир","Cashier-pass-123",false,true,true,true,true);
        var other = new AccessService(s,s.Gate,s.Clock); await other.LoginAsync("Кассир","Cashier-pass-123");
        var employee = (await s.Access.ListAsync()).Single(x => !x.IsAdmin); await s.Access.SaveUserAsync(employee.Id,employee.Login,null,false,false,true,true,true);
        await using var db = s.CreateDbContext(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => other.RequireAsync(db));
        for (int i=0;i<5;i++) await Assert.ThrowsAsync<InvalidOperationException>(() => other.LoginAsync("Владелец","bad"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.LoginAsync("Владелец","Test-password-123"));
        s.Clock.Now = s.Clock.Now.AddMinutes(6); await other.LoginAsync("Владелец","Test-password-123"); Assert.True(other.IsAdmin);
    }
    [Fact] public async Task DeactivatedCustomerStillExpiresAndCanBeRestored()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer(); await s.Settings.SaveAsync(10,100,1,300); await s.Operations.EarnBonusesAsync(id,1000,TestStore.Key());
        await s.Customers.SetActiveAsync(id,false); s.Clock.Now=s.Clock.Now.AddDays(2); await s.Operations.ProcessExpirationsAsync(); await s.Customers.SetActiveAsync(id,true);
        Assert.Equal(0,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance); Assert.Equal(2,(await s.Customers.HistoryAsync(id)).Count);
    }
    [Fact] public async Task DialogPreviewAndInvalidAmounts()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id=await s.Customer(); await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key()); await s.Settings.SaveAsync(5,30,null,300);
        var dialog = new BonusDialogViewModel(true,await s.Operations.GetSummaryAsync(id)) { PurchaseText="100,50", PointsText="30" };
        Assert.Contains("30",dialog.Preview); Assert.Equal(30,dialog.Validate().Points); dialog.PointsText="31"; Assert.Throws<ArgumentException>(()=>dialog.Validate()); dialog.PurchaseText="-5"; Assert.Throws<ArgumentException>(()=>dialog.Validate());
    }
    [Fact] public async Task CashierViewModelAddEarnRedeemAndErrorContainment()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); var ui = new FakeUi(); var model = new MainViewModel(s,s.Operations,s.Customers,s.Access,ui);
        ui.Answers.Enqueue("Покупатель"); ui.Answers.Enqueue("+7 (705) 123-45-67"); await model.AddCustomerAsync(); Assert.NotNull(model.SelectedCustomer);
        ui.Bonus=(10000,0); await model.EarnPointsAsync(); Assert.Equal(300,model.AvailableBalance);
        ui.Bonus=(1000,100); await model.RedeemPointsAsync(); Assert.Equal(200,model.AvailableBalance);
        ui.ThrowOnPrompt=true; await model.AddCustomerAsync(); Assert.Single(ui.Errors); Assert.False(model.IsBusy);
        await model.OpenAdministrationAsync(); Assert.True(ui.AdminOpened);
    }
    private sealed class FakeUi : IUserInteraction
    {
        public Queue<string?> Answers { get; } = new(); public List<Exception> Errors { get; } = new(); public bool ThrowOnPrompt,AdminOpened;
        public (decimal Purchase,decimal Points)? Bonus;
        public string? Prompt(string message,string title,string initialValue="",bool isPassword=false) => ThrowOnPrompt ? throw new InvalidOperationException("Тест ошибки диалога") : Answers.Dequeue();
        public void Notify(string message,string title="Касса лояльности") { }
        public bool Confirm(string message,string title) => true;
        public void OpenAuditLog() { }
        public void OpenBackupFolder(string path) { }
        public void ReportError(Exception ex,string operation) => Errors.Add(ex);
        public (decimal Purchase,decimal Points)? BonusOperation(bool redeem,CustomerSummary summary) => Bonus;
        public void OpenAdministration() => AdminOpened=true;
        public bool SwitchUser() => false;
    }
}
