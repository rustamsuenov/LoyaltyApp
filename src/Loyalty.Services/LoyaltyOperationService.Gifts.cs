using System.Text.Json;
using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;
namespace Loyalty.Services;
public sealed partial class LoyaltyOperationService
{
    private static void AddCreditLot(LoyaltyDbContext db,Customer customer,LoyaltyTransaction entry,decimal amount,DateTime now,int? days,int offset)
    {
        db.BonusLots.Add(new BonusLot {CustomerId=customer.Id,EarnTransaction=entry,OriginalAmount=amount,Remaining=amount,EarnedAtUtc=now,ExpiresAtUtc=ShopCalendar.Expiration(now,days,offset),UtcOffsetMinutes=offset});
    }
    // Вызывается только внутри общей транзакции БД: регистрация+подарок либо обработка дней рождения.
    internal static async Task GrantGiftAsync(LoyaltyDbContext db,Customer customer,MarketingSettings gifts,Settings rules,TransactionType type,int year,DateTime now,string actor,int? employeeId)
    {
        if(await db.GiftClaims.AnyAsync(x=>x.CustomerId==customer.Id&&x.Kind==(int)type&&x.OccasionYear==year))return;
        decimal amount=type==TransactionType.WelcomeGift?gifts.WelcomeAmount:gifts.BirthdayAmount;
        int? days=type==TransactionType.WelcomeGift?gifts.WelcomeDays:gifts.BirthdayDays;
        customer.BonusBalance+=amount;
        string description=type==TransactionType.WelcomeGift?"Приветственный подарок":$"Подарок на день рождения за {year} год";
        var entry=new LoyaltyTransaction {CustomerId=customer.Id,Timestamp=now,TransactionType=type,Amount=amount,BalanceAfter=customer.BonusBalance,Actor=actor,EmployeeId=employeeId,Comment=description,OperationId=$"gift:{(int)type}:{customer.Id}:{year}",GiftOccasionYear=year,GiftRulesSnapshot=JsonSerializer.Serialize(new {gifts, rules.UtcOffsetMinutes, amount, days, rule="29 февраля → 28 февраля; окно: день рождения и 6 следующих дней"})};
        db.LoyaltyTransactions.Add(entry); AddCreditLot(db,customer,entry,amount,now,days,rules.UtcOffsetMinutes);
        db.GiftClaims.Add(new GiftClaim {CustomerId=customer.Id,Kind=(int)type,OccasionYear=year,Transaction=entry});
        db.AuditEntries.Add(new AuditEntry {Timestamp=now,Actor=actor,Action=$"{description}: клиент #{customer.Id}, {amount} бонусов; срок {(days?.ToString()??"бессрочно")}"});
    }
    public Task<int> ProcessBirthdaysAsync(int? customerId = null) => Task.Run(async () =>
    {
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();
        var gifts=await db.MarketingSettings.SingleAsync();if(!gifts.BirthdayEnabled||gifts.BirthdayEnabledSinceUtc is null)return 0;
        var rules=await db.Settings.SingleAsync();var now=clock.GetUtcNow().UtcDateTime;var today=ShopCalendar.Local(now,rules.UtcOffsetMinutes).Date;
        var enabled=ShopCalendar.Local(gifts.BirthdayEnabledSinceUtc.Value,rules.UtcOffsetMinutes).Date;
        var customers=await db.Customers.Where(x=>x.IsActive&&x.BirthDay!=null&&x.BirthMonth!=null&&(customerId==null||x.Id==customerId)).ToListAsync();
        await using var tx=await db.Database.BeginTransactionAsync();int issued=0;
        foreach(var c in customers)
        {
            foreach(int year in new[]{today.Year-1,today.Year})
            {
                if(year<1900)continue;var occasion=BirthdayDate(year,c.BirthMonth!.Value,c.BirthDay!.Value);
                var registered=ShopCalendar.Local(c.RegistrationDate,rules.UtcOffsetMinutes).Date;
                if(occasion<enabled||occasion<registered||occasion>today||(today-occasion).Days>6)continue;
                if(await db.GiftClaims.AnyAsync(x=>x.CustomerId==c.Id&&x.Kind==7&&x.OccasionYear==year))continue;
                await ExpireCoreAsync(db,c.Id,now);
                await GrantGiftAsync(db,c,gifts,rules,TransactionType.BirthdayGift,year,now,"Система",null);issued++;
            }
        }
        await db.SaveChangesAsync();await tx.CommitAsync();return issued;
    });
    public static DateTime BirthdayDate(int year,int month,int day) => new(year,month,month==2&&day==29&&!DateTime.IsLeapYear(year)?28:day);
}
