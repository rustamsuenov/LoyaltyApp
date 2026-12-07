using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Services;

public sealed partial class LoyaltyOperationService(IDbContextFactory<LoyaltyDbContext> factory, DatabaseGate gate, AccessService access, TimeProvider clock)
{
    public Task<LoyaltyTransaction> EarnBonusesAsync(int customerId, decimal purchaseAmount, string operationId, string? comment = null, string? expectedOffer = null) =>
        ConductAsync(customerId, TransactionType.Earn, purchaseAmount, 0, operationId, comment, expectedOffer);
    public Task<LoyaltyTransaction> RedeemBonusesAsync(int customerId, decimal points, decimal purchaseAmount, string operationId, string? comment = null) =>
        ConductAsync(customerId, TransactionType.Redeem, purchaseAmount, points, operationId, comment);
    public Task<LoyaltyTransaction> CorrectAsync(int customerId, decimal points, string operationId, string reason) =>
        ConductAsync(customerId, TransactionType.Correction, null, points, operationId, reason);

    private async Task<LoyaltyTransaction> ConductAsync(int id, TransactionType type, decimal? purchase, decimal points, string key, string? comment, string? expectedOffer = null)
    {
        if (!Guid.TryParseExact(key, "N", out _)) throw new ArgumentException("Некорректный идентификатор операции.");
        if (purchase is not null) LoyaltyCalculationService.ValidatePurchase(purchase.Value);
        if (type != TransactionType.Earn && (points == 0 || decimal.Truncate(points) != points || Math.Abs(points) > 1_000_000_000m || (type == TransactionType.Redeem && points < 0)))
            throw new ArgumentException("Укажите положительное целое количество бонусов (для корректировки допускается минус).");
        if (type == TransactionType.Correction && string.IsNullOrWhiteSpace(comment)) throw new ArgumentException("Укажите причину корректировки.");
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, type == TransactionType.Correction, type == TransactionType.Earn ? "earn" : "redeem");
        string hash = expectedOffer is null ? Hash(new { id, type, purchase, points, comment, actor = actor.Id }) : Hash(new { id, type, purchase, points, comment, expectedOffer, actor = actor.Id });
        var existing = await db.LoyaltyTransactions.SingleOrDefaultAsync(x => x.OperationId == key);
        if (existing is not null) return SameRequest(existing, hash);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var customer = await db.Customers.FindAsync(id) ?? throw new InvalidOperationException("Клиент не найден.");
        if (!customer.IsActive) throw new InvalidOperationException("Клиент деактивирован.");
        var now = clock.GetUtcNow().UtcDateTime;
        await ExpireCoreAsync(db, id, now);
        var rules = await db.Settings.SingleAsync();
        var offer = await CampaignPolicy.ResolveAsync(db, rules, now);
        if (type == TransactionType.Earn && expectedOffer is not null && expectedOffer != offer.OfferKey) throw new InvalidOperationException("Условия начисления изменились. Откройте диалог заново и проверьте итог.");
        decimal amount = type switch {
            TransactionType.Earn => LoyaltyCalculationService.CalculateEarnAtEffectiveRate(purchase!.Value, offer.EffectivePercent),
            TransactionType.Redeem => -points,
            _ => points
        };
        if (type == TransactionType.Redeem && points > LoyaltyCalculationService.RedemptionLimit(purchase!.Value, rules.MaxRedeemPercent, customer.BonusBalance))
            throw new InvalidOperationException("Списание превышает баланс или разрешённую долю покупки. Обновите доступный лимит.");
        if (customer.BonusBalance + amount < 0) throw new InvalidOperationException("Недостаточно бонусов.");
        customer.BonusBalance += amount;
        var entry = new LoyaltyTransaction {
            CustomerId = id, Timestamp = now, TransactionType = type, Amount = amount, PurchaseAmount = purchase,
            BalanceAfter = customer.BonusBalance, OperationId = key, RequestHash = hash, Actor = actor.Login, EmployeeId = actor.Id,
            EarnPercentSnapshot = type == TransactionType.Earn ? rules.EarnPercent : null,
            CampaignId = type == TransactionType.Earn ? offer.Campaign?.Id : null,
            CampaignName = type == TransactionType.Earn ? offer.Campaign?.Name : null,
            CampaignMultiplier = type == TransactionType.Earn ? offer.Campaign?.Multiplier : null,
            CampaignSnapshot = type == TransactionType.Earn ? offer.OfferKey : null,
            Comment = comment ?? (type == TransactionType.Earn ? $"{offer.Description} с покупки {purchase:N2} ₸" : $"Списание с покупки {purchase:N2} ₸")
        };
        db.LoyaltyTransactions.Add(entry);
        if (amount > 0) AddCreditLot(db, customer, entry, amount, now, rules.ExpirationDays, rules.UtcOffsetMinutes);
        if (amount < 0) await AllocateAsync(db, id, -amount, entry);
        db.AuditEntries.Add(new AuditEntry { Timestamp = now, Actor = actor.Login, Action = $"{(type == TransactionType.Earn ? "Начисление" : type == TransactionType.Redeem ? "Списание" : "Корректировка")}: клиент #{id}; бонусы {amount}; операция {key}" });
        await db.SaveChangesAsync(); await transaction.CommitAsync(); return entry;
    }
    public async Task<LoyaltyTransaction> CancelTransactionAsync(long originalTransactionId, string reason, string operationId)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Укажите причину отмены.");
        if (!Guid.TryParseExact(operationId, "N", out _)) throw new ArgumentException("Некорректный идентификатор операции.");
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, true);
        string hash = Hash(new { originalTransactionId, reason, actor = actor.Id });
        var duplicate = await db.LoyaltyTransactions.SingleOrDefaultAsync(x => x.OperationId == operationId);
        if (duplicate is not null) return SameRequest(duplicate, hash);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var original = await db.LoyaltyTransactions.FindAsync(originalTransactionId) ?? throw new InvalidOperationException("Операция не найдена.");
        if (original.TransactionType is TransactionType.Cancellation or TransactionType.Expiration) throw new InvalidOperationException("Отмена отмены или сгорания не поддерживается. Используйте корректировку с причиной.");
        if (await db.LoyaltyTransactions.AnyAsync(x => x.RelatedTransactionId == originalTransactionId)) throw new InvalidOperationException("Операция уже отменена.");
        var customer = await db.Customers.FindAsync(original.CustomerId) ?? throw new InvalidOperationException("Клиент не найден.");
        var now = clock.GetUtcNow().UtcDateTime; await ExpireCoreAsync(db, customer.Id, now);
        decimal amount = -original.Amount;
        if (customer.BonusBalance + amount < 0) throw new InvalidOperationException("Недостаточно бонусов для отмены.");
        var entry = new LoyaltyTransaction { CustomerId = customer.Id, Timestamp = now, TransactionType = TransactionType.Cancellation, Amount = amount,
            BalanceAfter = customer.BonusBalance + amount, RelatedTransactionId = original.Id, Comment = $"Отмена #{original.Id}: {reason}", Actor = actor.Login, EmployeeId = actor.Id, OperationId = operationId, RequestHash = hash };
        db.LoyaltyTransactions.Add(entry);
        if (original.Amount > 0)
        {
            var lot = await db.BonusLots.SingleOrDefaultAsync(x => x.EarnTransactionId == original.Id);
            if (lot is not null)
            {
                if (lot.Remaining != original.Amount) throw new InvalidOperationException("Начисление уже частично израсходовано или истекло. Требуется отдельная корректировка с причиной.");
                lot.Remaining = 0;
                db.BonusAllocations.Add(new BonusAllocation { Transaction = entry, Lot = lot, Amount = original.Amount });
            }
            else await AllocateAsync(db, customer.Id, original.Amount, entry); // Отмена старого начисления за счёт доступных партий.
        }
        else if (amount > 0)
        {
            var allocations = await db.BonusAllocations.Include(x => x.Lot).Where(x => x.TransactionId == original.Id).ToListAsync();
            if (allocations.Count == 0) // Старое списание до появления учёта партий.
                db.BonusLots.Add(new BonusLot { CustomerId = customer.Id, EarnTransaction = entry, OriginalAmount = amount, Remaining = amount, EarnedAtUtc = now, IsLegacy = true });
            else foreach (var a in allocations) a.Lot.Remaining += a.Amount;
        }
        customer.BonusBalance += amount;
        db.AuditEntries.Add(new AuditEntry { Timestamp = now, Actor = actor.Login, Action = $"Отмена #{original.Id}: {reason}" });
        await db.SaveChangesAsync();
        // Возвращённые бонусы сохраняют прежний срок; истёкшие снова сгорают в этой же транзакции.
        await ExpireCoreAsync(db, customer.Id, now); await db.SaveChangesAsync();
        await transaction.CommitAsync(); return entry;
    }
    private static async Task AllocateAsync(LoyaltyDbContext db, int customerId, decimal amount, LoyaltyTransaction entry)
    {
        var lots = await db.BonusLots.Where(x => x.CustomerId == customerId && x.Remaining > 0)
            .OrderBy(x => x.ExpiresAtUtc == null).ThenBy(x => x.ExpiresAtUtc).ThenBy(x => x.Id).ToListAsync();
        foreach (var lot in lots)
        {
            if (amount == 0) break;
            decimal spent = Math.Min(lot.Remaining, amount);
            if (spent <= 0) continue; // Партия могла сгореть в этой же транзакции, ещё до сохранения.
            lot.Remaining -= spent; amount -= spent;
            db.BonusAllocations.Add(new BonusAllocation { Transaction = entry, Lot = lot, Amount = spent });
        }
        if (amount != 0) throw new InvalidOperationException("Не совпадают баланс и партии бонусов. Операция отменена.");
    }
    private static async Task ExpireCoreAsync(LoyaltyDbContext db, int? customerId, DateTime now)
    {
        var lots = await db.BonusLots.Include(x => x.Customer)
            .Where(x => (customerId == null || x.CustomerId == customerId) && x.Remaining > 0 && x.ExpiresAtUtc != null && x.ExpiresAtUtc <= now)
            .OrderBy(x => x.ExpiresAtUtc).ThenBy(x => x.Id).ToListAsync();
        foreach (var lot in lots)
        {
            decimal expired = lot.Remaining; if (expired <= 0) continue; lot.Remaining = 0; lot.Customer.BonusBalance -= expired;
            var entry = new LoyaltyTransaction { CustomerId = lot.CustomerId, Timestamp = now, TransactionType = TransactionType.Expiration, Amount = -expired, BalanceAfter = lot.Customer.BonusBalance, Actor = "Система", Comment = $"Истечение срока партии #{lot.Id}; срок {ShopCalendar.Local(lot.ExpiresAtUtc!.Value, lot.UtcOffsetMinutes):dd.MM.yyyy HH:mm}" };
            db.LoyaltyTransactions.Add(entry); db.BonusAllocations.Add(new BonusAllocation { Transaction = entry, Lot = lot, Amount = expired });
        }
    }
    public async Task ProcessExpirationsAsync()
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await ExpireCoreAsync(db, null, clock.GetUtcNow().UtcDateTime); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task<CustomerSummary> GetSummaryAsync(int id)
    {
        await ProcessBirthdaysAsync(id);
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(); var now = clock.GetUtcNow().UtcDateTime;
        await ExpireCoreAsync(db, id, now); await db.SaveChangesAsync(); await tx.CommitAsync();
        var customer = await db.Customers.AsNoTracking().SingleAsync(x => x.Id == id);
        var rules = await db.Settings.AsNoTracking().SingleAsync();
        var lots = await db.BonusLots.AsNoTracking().Where(x => x.CustomerId == id && x.Remaining > 0 && x.ExpiresAtUtc != null).ToListAsync();
        var last = await db.LoyaltyTransactions.Where(x=>x.CustomerId==id && x.PurchaseAmount!=null && (x.TransactionType==TransactionType.Earn||x.TransactionType==TransactionType.Redeem) && !db.LoyaltyTransactions.Any(c=>c.RelatedTransactionId==x.Id)).OrderByDescending(x=>x.Timestamp).Select(x=>(DateTime?)x.Timestamp).FirstOrDefaultAsync();
        return new CustomerSummary(customer, lots.Where(x => x.ExpiresAtUtc <= now.AddDays(7)).Sum(x => x.Remaining), lots.Min(x => x.ExpiresAtUtc), rules, await CampaignPolicy.ResolveAsync(db, rules, now), last, (await db.StoreProfiles.SingleAsync()).BonusUnit);
    }
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static LoyaltyTransaction SameRequest(LoyaltyTransaction entry, string hash) => entry.RequestHash == hash ? entry : throw new InvalidOperationException("Идентификатор уже использован для другой операции.");
}
public sealed record CustomerSummary(Customer Customer, decimal ExpiringSoon, DateTime? NextExpiryUtc, Settings Settings, EarnOffer? Offer = null, DateTime? LastPurchaseActivityUtc = null, string BonusUnit = "бонусов");
