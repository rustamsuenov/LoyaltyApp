using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;
namespace Loyalty.Services;
public sealed record DailyBonus(DateTime Day,decimal Issued,decimal Redeemed);
public sealed record AnalyticsReport(int Customers,int NewCustomers,int ActiveCustomers,decimal Issued,decimal Redeemed,decimal Expired,decimal Obligations,int Operations,decimal CampaignIssued,decimal Corrections,decimal EnteredPurchaseAmounts,IReadOnlyList<DailyBonus> Daily);
public sealed record CustomerSegmentRow(int Id,string Name,string Phone,decimal Balance,string Birthday,bool IsActive,DateTime Registered,DateTime? LastActivity,string Segment);
public sealed class AnalyticsService(IDbContextFactory<LoyaltyDbContext> factory,DatabaseGate gate,AccessService access,TimeProvider clock)
{
    // Microsoft.Data.Sqlite выполняет I/O синхронно: весь запрос и агрегация вынесены с UI-потока.
    public Task<AnalyticsReport> ReportAsync(DateTime first,DateTime last)=>Task.Run(async()=>
    {
        if(first.Date>last.Date||last.Year>=9999||(last-first).TotalDays>3660)throw new ArgumentException("Период: от одного дня до 10 лет; начало не позже окончания.");
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();await access.RequireAsync(db,true);
        var rules=await db.Settings.SingleAsync();DateTime begin=Utc(first.Date,rules.UtcOffsetMinutes),end=Utc(last.Date.AddDays(1),rules.UtcOffsetMinutes);
        await using var read=await db.Database.BeginTransactionAsync();
        var customers=await db.Customers.AsNoTracking().ToListAsync();
        var rows=await db.LoyaltyTransactions.AsNoTracking().Include(x=>x.RelatedTransaction).Where(x=>x.Timestamp>=begin&&x.Timestamp<end).ToListAsync();
        var lots=await db.BonusLots.AsNoTracking().Where(x=>x.Remaining>0).ToListAsync();var now=clock.GetUtcNow().UtcDateTime;
        decimal issued=0,redeemed=0,expired=0,campaign=0,corrections=0;
        var daily=new SortedDictionary<DateTime,(decimal Issue,decimal Redeem)>();
        foreach(var row in rows)
        {
            var origin=row.TransactionType==TransactionType.Cancellation?row.RelatedTransaction:row;
            if(origin is null)continue;decimal i=0,r=0;
            switch(origin.TransactionType)
            {
                case TransactionType.Earn:case TransactionType.WelcomeGift:case TransactionType.BirthdayGift: issued+=row.Amount;i=row.Amount;if(origin.CampaignId!=null)campaign+=row.Amount;break;
                case TransactionType.Redeem:redeemed-=row.Amount;r=-row.Amount;break;
                case TransactionType.Expiration:expired-=row.Amount;break;
                case TransactionType.Correction:corrections+=row.Amount;break;
            }
            var day=ShopCalendar.Local(row.Timestamp,rules.UtcOffsetMinutes).Date;daily.TryGetValue(day,out var current);daily[day]=(current.Issue+i,current.Redeem+r);
        }
        // Покупки не считаются: суммы введены вручную; Earn и Redeem могут относиться к одному чеку.
        var cancelled=await db.LoyaltyTransactions.Where(x=>x.RelatedTransactionId!=null).Select(x=>x.RelatedTransactionId!.Value).ToListAsync();var cancelledIds=cancelled.ToHashSet();
        decimal inputAmounts=rows.Where(x=>x.TransactionType==TransactionType.Earn&&!cancelledIds.Contains(x.Id)).Sum(x=>x.PurchaseAmount??0);
        return new AnalyticsReport(customers.Count,customers.Count(x=>x.RegistrationDate>=begin&&x.RegistrationDate<end),rows.Select(x=>x.CustomerId).Distinct().Count(),issued,redeemed,expired,lots.Where(x=>x.ExpiresAtUtc is null||x.ExpiresAtUtc>now).Sum(x=>x.Remaining),rows.Count,campaign,corrections,inputAmounts,daily.Select(x=>new DailyBonus(x.Key,x.Value.Issue,x.Value.Redeem)).ToList());
    });
    public Task<List<CustomerSegmentRow>> SegmentsAsync(string segment,string query,int newDays=30,int activeDays=30,int inactiveDays=90)=>Task.Run(async()=>
    {
        if(newDays<1||activeDays<1||inactiveDays<activeDays||inactiveDays>3650)throw new ArgumentException("Периоды должны быть положительными, неактивность — не короче активности (до 3650 дней).");
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();await access.RequireAsync(db,true);
        var rules=await db.Settings.SingleAsync();var now=clock.GetUtcNow().UtcDateTime;
        var cancelled=(await db.LoyaltyTransactions.Where(x=>x.RelatedTransactionId!=null).Select(x=>x.RelatedTransactionId!.Value).ToListAsync()).ToHashSet();
        var activity=await db.LoyaltyTransactions.AsNoTracking().Where(x=>(x.TransactionType==TransactionType.Earn||x.TransactionType==TransactionType.Redeem)&&x.PurchaseAmount!=null).ToListAsync();
        var latest=activity.Where(x=>!cancelled.Contains(x.Id)).GroupBy(x=>x.CustomerId).ToDictionary(x=>x.Key,x=>x.Max(t=>t.Timestamp));
        var all=await db.Customers.AsNoTracking().ToListAsync();var result=new List<CustomerSegmentRow>();
        foreach(var c in all)
        {
            DateTime? last=latest.TryGetValue(c.Id,out var date)?date:null;
            bool recent=c.RegistrationDate>=now.AddDays(-newDays),active=last>=now.AddDays(-activeDays),inactive=(last??c.RegistrationDate)<now.AddDays(-inactiveDays);
            if(segment=="Новые"&&!recent||segment=="Активные"&&!active||segment=="Неактивные"&&!inactive||segment=="Отключённые"&&c.IsActive)continue;
            if(!string.IsNullOrWhiteSpace(query)&&!c.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)&&!c.PhoneNumber.Contains(LoyaltyCalculationService.NormalizePhoneNumber(query) is {Length:>0} digits?digits:query)&&c.Id.ToString()!=query)continue;
            result.Add(new(c.Id,c.Name,c.PhoneNumber,c.BonusBalance,c.BirthDay is null?"—":$"{c.BirthDay:00}.{c.BirthMonth:00}"+(c.BirthYear is null?"":$".{c.BirthYear}"),c.IsActive,ShopCalendar.Local(c.RegistrationDate,rules.UtcOffsetMinutes),last is null?null:ShopCalendar.Local(last.Value,rules.UtcOffsetMinutes),active?"Активность по покупкам":recent?"Новый":inactive?"Давно нет активности":"Нет недавней активности"));
        }
        return result.OrderBy(x=>x.Name).ToList();
    });
    public Task<List<LoyaltyTransaction>> HistoryAsync(DateTime first,DateTime last,TransactionType? type=null,int? customerId=null,bool giftsOnly=false)=>Task.Run(async()=>
    {
        if(first.Date>last.Date||last.Year>=9999)throw new ArgumentException("Проверьте период.");
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();await access.RequireAsync(db,true);var rules=await db.Settings.SingleAsync();
        var start=Utc(first.Date,rules.UtcOffsetMinutes);var end=Utc(last.Date.AddDays(1),rules.UtcOffsetMinutes);
        return await db.LoyaltyTransactions.AsNoTracking().Where(x=>x.Timestamp>=start&&x.Timestamp<end&&(type==null||x.TransactionType==type)&&(customerId==null||x.CustomerId==customerId)&&(!giftsOnly||x.TransactionType==TransactionType.WelcomeGift||x.TransactionType==TransactionType.BirthdayGift)).OrderByDescending(x=>x.Id).Take(5000).ToListAsync();
    });
    private static DateTime Utc(DateTime date,int offset)=>DateTime.SpecifyKind(date.AddMinutes(-offset),DateTimeKind.Utc);
}
