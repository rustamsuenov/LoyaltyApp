using Loyalty.Core.Enums;
using Loyalty.Data;
using Loyalty.Services;
using Microsoft.EntityFrameworkCore;
#pragma warning disable xUnit1051
namespace Loyalty.UnitTests;
public sealed class MarketingBoundaryTests
{
    [Fact] public async Task FractionalMultiplierDoesNotRoundEffectiveRateBeforePoints()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Settings.SaveAsync(2.55m,100,null,300);
        await new MarketingService(s,s.Gate,s.Access,s.Clock).SaveCampaignAsync(null,"Дробная акция",new(2026,11,1),new(2026,11,7),1.25m,true);
        var summary=await s.Operations.GetSummaryAsync(id);Assert.Equal(3.1875m,summary.Offer!.EffectivePercent);
        var dialog=new Loyalty.Wpf.ViewModels.BonusDialogViewModel(false,summary){PurchaseText="1000000"};
        Assert.Contains("31",dialog.Preview);Assert.DoesNotContain("Процент должен",dialog.Preview);
        var tx=await s.Operations.EarnBonusesAsync(id,1000000,TestStore.Key(),expectedOffer:summary.Offer.OfferKey);Assert.Equal(31875m,tx.Amount);
        Assert.Equal(32m,LoyaltyCalculationService.CalculateEarnAtEffectiveRate(1000,3.1875m));
    }
    [Fact] public async Task MissedBirthdayAtSevenDaysIsExcluded()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Клиент","7051234567",null,10,11,null);
        await new MarketingService(s,s.Gate,s.Access,s.Clock).SaveRulesAsync(false,200,30,true,500,14);
        s.Clock.Now=new(2026,11,17,8,0,0,TimeSpan.Zero);Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync());Assert.Equal(0,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
    }
    [Fact] public async Task ConcurrentBirthdayChecksIssueOnceAndDisabledRulesStopGifts()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Клиент","7051234567",null,1,11,null);
        var marketing=new MarketingService(s,s.Gate,s.Access,s.Clock);await marketing.SaveRulesAsync(false,200,30,true,500,14);
        var counts=await Task.WhenAll(s.Operations.ProcessBirthdaysAsync(),s.Operations.ProcessBirthdaysAsync());Assert.Equal(1,counts.Sum());
        await marketing.SaveRulesAsync(false,200,30,false,500,14);int other=(await s.Customers.AddAsync("Другой","7011234567",1,11,null)).Id;Assert.Equal(0,await s.Operations.ProcessBirthdaysAsync());Assert.Equal(0,(await s.Operations.GetSummaryAsync(other)).Customer.BonusBalance);
    }
    [Fact] public async Task BirthdayGiftExpiryIsFromActualCatchupDate()
    {
        await using var s=new TestStore();await s.InitializeAsync();int id=await s.Customer();await s.Customers.UpdateAsync(id,"Клиент","7051234567",null,10,11,null);
        await new MarketingService(s,s.Gate,s.Access,s.Clock).SaveRulesAsync(false,200,30,true,500,1);
        s.Clock.Now=new(2026,11,12,8,0,0,TimeSpan.Zero);await s.Operations.ProcessBirthdaysAsync();
        await using(var db=s.CreateDbContext()){Assert.Equal(new DateTime(2026,11,12,19,0,0,DateTimeKind.Utc),(await db.BonusLots.SingleAsync()).ExpiresAtUtc);}
        s.Clock.Now=new(2026,11,12,19,0,0,TimeSpan.Zero);Assert.Equal(0,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
    }
    [Fact] public async Task BackupRestoreIncludesMarketingClaimsAndProfile()
    {
        await using var s=new TestStore();await s.InitializeAsync();var marketing=new MarketingService(s,s.Gate,s.Access,s.Clock);await marketing.SaveRulesAsync(true,200,30,false,500,14);int id=await s.Customer();
        await new StoreProfileService(s,s.Gate,s.Access,s.Clock).SaveAsync("Мой тестовый магазин","баллов","plum",null);
        await marketing.SaveCampaignAsync(null,"Подарочный день",new(2026,11,1),new(2026,11,7),2,true);
        string backup=await s.Backups.CreateBackupAsync(Path.Combine(s.DirectoryPath,"copies"));await s.Operations.EarnBonusesAsync(id,10000,TestStore.Key());await s.Backups.RestoreAsync(backup,s.PathName);await s.Access.LoginAsync("Владелец","Test-password-123");
        Assert.Equal(200,(await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);Assert.Equal("plum",(await new StoreProfileService(s,s.Gate,s.Access,s.Clock).GetAsync()).AccentKey);Assert.Single(await marketing.ListAsync());
        await using var db=s.CreateDbContext();Assert.Single(await db.GiftClaims.ToListAsync());await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public void LogoHeadersRejectOversizedDimensionsBeforeImageDecoding()
    {
        byte[] png=new byte[24];new byte[]{137,80,78,71,13,10,26,10}.CopyTo(png,0);"IHDR"u8.CopyTo(png.AsSpan(12));System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16),100000);System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20),100000);
        Assert.False(StoreProfileService.ValidLogoHeader(png));Assert.False(StoreProfileService.ValidLogoHeader(new byte[]{255,216,255}));
    }
}
