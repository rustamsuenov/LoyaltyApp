using System.Text.Json;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;
namespace Loyalty.Services;

public sealed record EarnOffer(decimal BasePercent, decimal EffectivePercent, Campaign? Campaign, string OfferKey)
{
    public string Description => Campaign is null ? $"Начисление {BasePercent:0.##}%" : $"{Campaign.Name}: ×{Campaign.Multiplier:0.##}, итог {EffectivePercent:0.####}%";
}
public static class CampaignPolicy
{
    public static async Task<EarnOffer> ResolveAsync(LoyaltyDbContext db, Settings rules, DateTime now)
    {
        var candidates = await db.Campaigns.AsNoTracking().Where(x=>x.IsEnabled && x.StartsAtUtc<=now && x.EndsAtUtc>now).ToListAsync();
        // Не суммируем. Итоговая ставка не выше 100%; недопустимые множители пропускаем.
        var chosen = candidates.Where(x=>rules.EarnPercent*x.Multiplier<=100m).OrderByDescending(x=>x.Multiplier).ThenBy(x=>x.Id).FirstOrDefault();
        string key = JsonSerializer.Serialize(new { rules.EarnPercent, rules.ExpirationDays, rules.UtcOffsetMinutes, campaign=chosen });
        return new(rules.EarnPercent,rules.EarnPercent*(chosen?.Multiplier??1m),chosen,key);
    }
    public static string Status(Campaign c, DateTime now) => !c.IsEnabled ? "Отключена" : now<c.StartsAtUtc ? "Запланирована" : now>=c.EndsAtUtc ? "Завершена" : "Активна";
}
public sealed class MarketingService(IDbContextFactory<LoyaltyDbContext> factory, DatabaseGate gate, AccessService access, TimeProvider clock)
{
    public async Task<List<Campaign>> ListAsync()
    {
        using var lease=await gate.EnterAsync(); await using var db=await factory.CreateDbContextAsync(); await access.RequireAsync(db,true);
        return await db.Campaigns.AsNoTracking().OrderByDescending(x=>x.Id).ToListAsync();
    }
    public async Task SaveCampaignAsync(int? id,string name,DateTime startLocal,DateTime endLocal,decimal multiplier,bool enabled)
    {
        if (string.IsNullOrWhiteSpace(name)||name.Trim().Length>100) throw new ArgumentException("Название акции: 1–100 символов.");
        if (multiplier<1||multiplier>10||decimal.Round(multiplier,2)!=multiplier) throw new ArgumentException("Множитель: от 1 до 10, до двух знаков после запятой.");
        if (endLocal.Date<startLocal.Date||endLocal.Year>=9999) throw new ArgumentException("Проверьте даты акции.");
        using var lease=await gate.EnterAsync(); await using var db=await factory.CreateDbContextAsync(); var actor=await access.RequireAsync(db,true);
        var rules=await db.Settings.SingleAsync(); var item=id is null?new Campaign():await db.Campaigns.FindAsync(id)??throw new InvalidOperationException("Акция не найдена.");
        string before=$"«{item.Name}», ×{item.Multiplier}, {(item.IsEnabled?"вкл":"выкл")}, {ShopCalendar.Local(item.StartsAtUtc,item.UtcOffsetMinutes):dd.MM.yyyy}–{ShopCalendar.Local(item.EndsAtUtc,item.UtcOffsetMinutes):dd.MM.yyyy}";
        item.Name=name.Trim(); item.Multiplier=multiplier; item.IsEnabled=enabled; item.UtcOffsetMinutes=rules.UtcOffsetMinutes;
        item.StartsAtUtc=DateTime.SpecifyKind(startLocal.Date.AddMinutes(-rules.UtcOffsetMinutes),DateTimeKind.Utc);
        item.EndsAtUtc=DateTime.SpecifyKind(endLocal.Date.AddDays(1).AddMinutes(-rules.UtcOffsetMinutes),DateTimeKind.Utc);
        if(id is null)db.Campaigns.Add(item);
        db.AuditEntries.Add(new AuditEntry { Timestamp=clock.GetUtcNow().UtcDateTime,Actor=actor.Login,Action=$"Акция: было {before}; сохранено «{item.Name}», ×{multiplier}, {(enabled?"вкл":"выкл")}, {startLocal:dd.MM.yyyy}–{endLocal:dd.MM.yyyy} включительно" }); await db.SaveChangesAsync();
    }
    public async Task<MarketingSettings> GetRulesAsync()
    {
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();await access.RequireAsync(db,true);return await db.MarketingSettings.AsNoTracking().SingleAsync();
    }
    public async Task SaveRulesAsync(bool welcome,decimal welcomeAmount,int? welcomeDays,bool birthday,decimal birthdayAmount,int? birthdayDays)
    {
        ValidateGift(welcomeAmount,welcomeDays); ValidateGift(birthdayAmount,birthdayDays);
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();var actor=await access.RequireAsync(db,true);
        await DatabaseMaintenance.SnapshotAsync(db.Database.GetDbConnection().ConnectionString,Path.Combine(Path.GetDirectoryName(db.Database.GetDbConnection().DataSource)!,"Backups"),"gift_rules");
        var rules=await db.MarketingSettings.SingleAsync();string before=JsonSerializer.Serialize(rules);var now=clock.GetUtcNow().UtcDateTime;
        if(birthday&&!rules.BirthdayEnabled)rules.BirthdayEnabledSinceUtc=now;
        rules.WelcomeEnabled=welcome;rules.WelcomeAmount=welcomeAmount;rules.WelcomeDays=welcomeDays;
        rules.BirthdayEnabled=birthday;rules.BirthdayAmount=birthdayAmount;rules.BirthdayDays=birthdayDays;
        db.SettingsChanges.Add(new SettingsChange {Timestamp=now,Actor=actor.Login,BeforeJson=before,AfterJson=JsonSerializer.Serialize(rules),Summary=$"Подарки: приветственные {(welcome?"вкл":"выкл")} {welcomeAmount}; день рождения {(birthday?"вкл":"выкл")} {birthdayAmount}"}); await db.SaveChangesAsync();
    }
    private static void ValidateGift(decimal amount,int? days)
    {
        if(amount<1||amount>1_000_000||amount!=decimal.Truncate(amount))throw new ArgumentException("Подарок: целое число от 1 до 1 000 000.");
        if(days is <1 or >36500)throw new ArgumentException("Срок подарка: 1–36500 дней или бессрочно.");
    }
}
