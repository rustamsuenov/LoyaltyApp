using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Data;
using Loyalty.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.Sqlite;
#pragma warning disable xUnit1051
namespace Loyalty.UnitTests;
public sealed class MarketingTests
{
    private static MarketingService Marketing(TestStore s)=>new(s,s.Gate,s.Access,s.Clock);
    private static AnalyticsService Analytics(TestStore s)=>new(s,s.Gate,s.Access,s.Clock);
    private static StoreProfileService Profile(TestStore s)=>new(s,s.Gate,s.Access,s.Clock);
    [Fact] public async Task DefaultsDoNotIssueGiftsToExistingOrNewCustomers()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Имя","7051234567",null,1,11,null);
        Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync());Assert.Equal(0,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        await using var db=s.CreateDbContext();Assert.Empty(await db.GiftClaims.ToListAsync());
    }
    [Fact] public async Task HighestCampaignMultiplierSnapshotAndNoDuplicate()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();var m=Marketing(s);
        await m.SaveCampaignAsync(null,"Двойные",new(2026,11,1),new(2026,11,5),2,true);
        await m.SaveCampaignAsync(null,"Тройные",new(2026,11,1),new(2026,11,2),3,true);
        string key=TestStore.Key();var offer=(await s.Operations.GetSummaryAsync(id)).Offer!;
        var tx=await s.Operations.EarnBonusesAsync(id,10000,key,expectedOffer:offer.OfferKey);Assert.Equal(900,tx.Amount);Assert.Equal("Тройные",tx.CampaignName);Assert.Equal(3,tx.CampaignMultiplier);
        Assert.Equal(tx.Id,(await s.Operations.EarnBonusesAsync(id,10000,key,expectedOffer:offer.OfferKey)).Id);
        var c=(await m.ListAsync()).Single(x=>x.Name=="Тройные");await m.SaveCampaignAsync(c.Id,"Изменена",new(2026,11,1),new(2026,11,2),4,false);
        await using var db=s.CreateDbContext();var old=await db.LoyaltyTransactions.SingleAsync();Assert.Equal("Тройные",old.CampaignName);Assert.Contains("Тройные",System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(old.CampaignSnapshot!).GetProperty("campaign").GetProperty("Name").GetString());
        Assert.Equal(600,(await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key())).Amount);
    }
    [Fact] public async Task CampaignDatesUseShopMidnightAndStalePreviewIsRejected()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();var m=Marketing(s);
        await m.SaveCampaignAsync(null,"Один день",new(2026,11,1),new(2026,11,1),2,true);
        s.Clock.Now=new(2026,11,1,18,59,59,TimeSpan.Zero);var quote=(await s.Operations.GetSummaryAsync(id)).Offer!;Assert.Equal(6,quote.EffectivePercent);
        s.Clock.Now=new(2026,11,1,19,0,0,TimeSpan.Zero);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s.Operations.EarnBonusesAsync(id,10000,TestStore.Key(),expectedOffer:quote.OfferKey));
        Assert.Equal(300,(await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key())).Amount);
        s.Clock.Now=new(2026,10,31,18,59,59,TimeSpan.Zero);Assert.Null((await s.Operations.GetSummaryAsync(id)).Offer!.Campaign);
    }
    [Fact] public async Task InvalidEffectiveRatesDoNotStackOrExceedHundred()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Settings.SaveAsync(40,100,null,300);var m=Marketing(s);
        await m.SaveCampaignAsync(null,"×3 недопустимо",new(2026,11,1),new(2026,11,5),3,true);await m.SaveCampaignAsync(null,"×2 допустимо",new(2026,11,1),new(2026,11,5),2,true);
        Assert.Equal(800,(await s.Operations.EarnBonusesAsync(id,1000,TestStore.Key())).Amount);
    }
    [Fact] public async Task WelcomeIsAtomicOnceAndNotRetroactive()
    {
        await using var s=new TestStore();await s.InitializeAsync();int old=await s.Customer();await Marketing(s).SaveRulesAsync(true,200,30,false,500,14);
        int id=(await s.Customers.AddAsync("Новый","7011234567",17,11,null)).Id;
        Assert.Equal(200,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);Assert.Equal(0,(await s.Operations.GetSummaryAsync(old)).Customer.BonusBalance);
        await s.Customers.UpdateAsync(id,"Новое имя","7011234568",null,17,11,2000);await s.Operations.GetSummaryAsync(id);await s.Operations.GetSummaryAsync(id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s.Customers.AddAsync("Дубликат","7011234568"));
        await using var db=s.CreateDbContext();Assert.Single(await db.GiftClaims.ToListAsync());Assert.Single(await db.BonusLots.ToListAsync());Assert.Equal(TransactionType.WelcomeGift,(await db.LoyaltyTransactions.SingleAsync()).TransactionType);
        await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public async Task BirthdayOnceAcrossRestartAndRuleChanges()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Именинник","7051234567",null,17,11,null);await Marketing(s).SaveRulesAsync(false,200,30,true,500,14);
        s.Clock.Now=new(2026,11,17,8,0,0,TimeSpan.Zero);Assert.Equal(1,await s.Operations.ProcessBirthdaysAsync());
        var restarted=new LoyaltyOperationService(s,s.Gate,s.Access,s.Clock);Assert.Equal(0,await restarted.ProcessBirthdaysAsync());
        await Marketing(s).SaveRulesAsync(false,200,30,true,900,30);await s.Customers.UpdateAsync(id,"Имя изменено","7051234568",null,18,11,null);s.Clock.Now=s.Clock.Now.AddDays(1);
        Assert.Equal(0,await restarted.ProcessBirthdaysAsync());Assert.Equal(500,(await restarted.GetSummaryAsync(id)).Customer.BonusBalance);
        await using var db=s.CreateDbContext();var gift=await db.LoyaltyTransactions.SingleAsync();Assert.Equal(2026,gift.GiftOccasionYear);Assert.NotNull(gift.GiftRulesSnapshot);
    }
    [Fact] public async Task MissedBirthdaysSevenDayWindowAndActivationCutoff()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Клиент","7051234567",null,10,11,null);
        s.Clock.Now=new(2026,11,11,8,0,0,TimeSpan.Zero);await Marketing(s).SaveRulesAsync(false,200,30,true,500,14);Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync()); // до включения
        await s.Customers.UpdateAsync(id,"Клиент","7051234567",null,12,11,null);s.Clock.Now=new(2026,11,18,8,0,0,TimeSpan.Zero);Assert.Equal(1,await s.Operations.ProcessBirthdaysAsync()); // +6
        int late=(await s.Customers.AddAsync("Поздний","7011234567",12,11,null)).Id;s.Clock.Now=s.Clock.Now.AddDays(1);Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync());Assert.Equal(0,(await s.Operations.GetSummaryAsync(late)).Customer.BonusBalance);
    }
    [Fact] public async Task BirthdayFebruary29AndNextYear()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Февраль","7051234567",null,29,2,null);await Marketing(s).SaveRulesAsync(false,200,30,true,500,14);
        s.Clock.Now=new(2027,2,28,8,0,0,TimeSpan.Zero);Assert.Equal(1,await s.Operations.ProcessBirthdaysAsync());
        s.Clock.Now=new(2028,2,28,8,0,0,TimeSpan.Zero);Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync());s.Clock.Now=s.Clock.Now.AddDays(1);Assert.Equal(1,await s.Operations.ProcessBirthdaysAsync());
        await using var db=s.CreateDbContext();Assert.Equal(new[]{2027,2028},await db.GiftClaims.OrderBy(x=>x.OccasionYear).Select(x=>x.OccasionYear).ToArrayAsync());
    }
    [Fact] public async Task DecemberBirthdayCatchupKeepsPreviousCalendarYear()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Декабрь","7051234567",null,31,12,null);await Marketing(s).SaveRulesAsync(false,200,30,true,500,14);
        s.Clock.Now=new(2027,1,6,8,0,0,TimeSpan.Zero);Assert.Equal(1,await s.Operations.ProcessBirthdaysAsync());
        await using var db=s.CreateDbContext();Assert.Equal(2026,(await db.GiftClaims.SingleAsync()).OccasionYear);
    }
    [Fact] public async Task GiftExpiryFefoAndCancellationDoNotReissueGift()
    {
        await using var s=new TestStore();await s.InitializeAsync();await Marketing(s).SaveRulesAsync(true,200,1,false,500,14);int id=await s.Customer();await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key());
        await s.Operations.RedeemBonusesAsync(id,250,1000,TestStore.Key());Assert.Equal(250,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        s.Clock.Now=s.Clock.Now.AddDays(2);await s.Operations.ProcessExpirationsAsync();Assert.Equal(250,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        int other=(await s.Customers.AddAsync("Другой","7011234567")).Id;
        await using(var db=s.CreateDbContext()){var gift=await db.LoyaltyTransactions.SingleAsync(x=>x.CustomerId==other);await s.Operations.CancelTransactionAsync(gift.Id,"Ошибочный подарок",TestStore.Key());}
        Assert.Equal(0,(await s.Operations.GetSummaryAsync(other)).Customer.BonusBalance);await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public async Task GiftActuallyExpiresAfterClosedPeriod()
    {
        await using var s=new TestStore();await s.InitializeAsync();await Marketing(s).SaveRulesAsync(true,200,1,false,500,14);int id=await s.Customer();s.Clock.Now=s.Clock.Now.AddDays(2);
        Assert.Equal(0,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);await using var db=s.CreateDbContext();Assert.Single(await db.LoyaltyTransactions.Where(x=>x.TransactionType==TransactionType.Expiration).ToListAsync());
    }
    [Fact] public async Task MarketingProfileAndAnalyticsRequireAdmin()
    {
        await using var s=new TestStore();await s.InitializeAsync();await s.Access.SaveUserAsync(null,"Кассир","Cashier-pass-123",false,true,true,true,true);await s.Access.LoginAsync("Кассир","Cashier-pass-123");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Marketing(s).SaveRulesAsync(true,200,30,true,500,14));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Marketing(s).ListAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Profile(s).SaveAsync("Магазин","баллов","blue",null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Analytics(s).ReportAsync(new(2026,11,1),new(2026,11,30)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Analytics(s).SegmentsAsync("Все",""));
    }
    [Fact] public async Task ProfilePersistsAndRejectsMalformedResource()
    {
        await using var s=new TestStore();await s.InitializeAsync();await Profile(s).SaveAsync("Магазин у дома","баллов","blue",null);
        var p=await new StoreProfileService(s,s.Gate,s.Access,s.Clock).GetAsync();Assert.Equal("Магазин у дома",p.StoreName);Assert.Equal("баллов",p.BonusUnit);Assert.Equal("blue",p.AccentKey);
        await Assert.ThrowsAsync<ArgumentException>(()=>Profile(s).SaveAsync("Название","баллов","forest",new byte[20]));
        Assert.False(StoreProfileService.ValidLogoHeader(new byte[2_097_153]));Assert.False(StoreProfileService.ValidLogoHeader([]));
    }
    [Fact] public async Task AnalyticsUsesLedgerIncludingCancellationsAndExcludesFakeSales()
    {
        await using var s=new TestStore();await s.InitializeAsync();await Marketing(s).SaveRulesAsync(true,200,null,false,500,14);int id=await s.Customer();
        await Marketing(s).SaveCampaignAsync(null,"×2",new(2026,11,1),new(2026,11,5),2,true);await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key());
        var debit=await s.Operations.RedeemBonusesAsync(id,100,1000,TestStore.Key());await s.Operations.CancelTransactionAsync(debit.Id,"Ошибка",TestStore.Key());await s.Operations.CorrectAsync(id,50,TestStore.Key(),"Корректировка");
        var r=await Analytics(s).ReportAsync(new(2026,11,1),new(2026,11,1));Assert.Equal(800,r.Issued);Assert.Equal(0,r.Redeemed);Assert.Equal(600,r.CampaignIssued);Assert.Equal(50,r.Corrections);Assert.Equal(850,r.Obligations);Assert.Equal(10000,r.EnteredPurchaseAmounts);Assert.Equal(5,r.Operations);Assert.Equal(1,r.ActiveCustomers);
        Assert.Single(await Analytics(s).SegmentsAsync("Активные",""));
        int giftOnly=(await s.Customers.AddAsync("Только подарок","7011234567")).Id;await s.Operations.CorrectAsync(giftOnly,10,TestStore.Key(),"Ручное");Assert.Single(await Analytics(s).SegmentsAsync("Активные",""));
    }
    [Fact] public async Task CancellationOutsideOriginalPeriodIsNegativeNetIssue()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();var tx=await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key());s.Clock.Now=s.Clock.Now.AddDays(1);await s.Operations.CancelTransactionAsync(tx.Id,"Отмена",TestStore.Key());
        var r=await Analytics(s).ReportAsync(new(2026,11,2),new(2026,11,2));Assert.Equal(-300,r.Issued);Assert.Equal(0,r.EnteredPurchaseAmounts);Assert.Equal(0,r.Obligations);
    }
    [Fact] public async Task EmptyAnalyticsHasNoInventedValues()
    {
        await using var s=new TestStore();await s.InitializeAsync();var r=await Analytics(s).ReportAsync(new(2026,11,1),new(2026,11,30));Assert.Equal(0,r.Customers);Assert.Equal(0,r.Issued);Assert.Equal(0,r.Obligations);Assert.Empty(r.Daily);Assert.Empty(await Analytics(s).SegmentsAsync("Все",""));
    }
    [Fact] public async Task UpdateDuplicatePhoneRollsBackAndKeepsGiftCount()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();int other=(await s.Customers.AddAsync("Другой","7011234567")).Id;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>s.Customers.UpdateAsync(other,"Новое","7051234567",null,null,null,null));
        Assert.Equal("7011234567",(await s.Operations.GetSummaryAsync(other)).Customer.PhoneNumber);
        await Assert.ThrowsAsync<ArgumentException>(()=>s.Customers.UpdateAsync(id,"Имя","7051234567",null,31,2,null));
    }
    [Fact] public async Task MigrationFrom11PreservesLotsAllocationsStaffAndRules()
    {
        await using var s=new TestStore();
        await using(var db=s.CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261022145651_PreserveLegacyBalances");
            string hash=AccessService.Hash("Old-password-123");
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Users (Login,NormalizedLogin,PasswordHash,IsAdmin,IsActive,CanEarn,CanRedeem,CanRegister,FailedAttempts) VALUES ('Старый','СТАРЫЙ',{hash},1,1,1,1,1,0)");
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Customers (Id,Name,PhoneNumber,RegistrationDate,BonusBalance,IsActive,Note) VALUES (1,'Старый клиент','7051234567',638000000000000000,200,1,'Заметка'); INSERT INTO LoyaltyTransactions (Id,CustomerId,Timestamp,TransactionType,Amount,PurchaseAmount,BalanceAfter,Comment,Actor,EmployeeId) VALUES (1,1,638000000000000000,1,300,1000000,300,'Начисление','Старый',1),(2,1,638000000000000001,2,-100,100000,200,'Списание','Старый',1); INSERT INTO BonusLots (Id,CustomerId,EarnTransactionId,OriginalAmount,Remaining,EarnedAtUtc,ExpiresAtUtc,UtcOffsetMinutes,IsLegacy) VALUES (1,1,1,300,200,638000000000000000,640000000000000000,300,0); INSERT INTO BonusAllocations (TransactionId,LotId,Amount) VALUES (2,1,100); UPDATE Settings SET EarnPercent=500, MaxRedeemPercent=3000,ExpirationDays=90;");
        }
        await DatabaseMaintenance.InitializeAsync(s.PathName);await DatabaseMaintenance.InitializeAsync(s.PathName);
        await using var current=s.CreateDbContext();Assert.Equal(200,(await current.Customers.SingleAsync()).BonusBalance);Assert.Equal(200,(await current.BonusLots.SingleAsync()).Remaining);Assert.Equal(640000000000000000,(await current.BonusLots.SingleAsync()).ExpiresAtUtc!.Value.Ticks);Assert.Single(await current.BonusAllocations.ToListAsync());Assert.Equal(2,await current.LoyaltyTransactions.CountAsync());Assert.Equal(5,(await current.Settings.SingleAsync()).EarnPercent);Assert.False((await current.MarketingSettings.SingleAsync()).BirthdayEnabled);Assert.Null((await current.Customers.SingleAsync()).BirthDay);
        await s.Access.LoginAsync("Старый","Old-password-123");Assert.True(s.Access.IsAdmin);
        await Assert.ThrowsAsync<SqliteException>(()=>current.Database.ExecuteSqlRawAsync("DELETE FROM LoyaltyTransactions"));await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
}
