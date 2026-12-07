using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;
namespace Loyalty.Services;

public sealed class CustomerService(IDbContextFactory<LoyaltyDbContext> factory, AccessService access, DatabaseGate gate, TimeProvider clock)
{
    public async Task<List<Customer>> SearchAsync(string query, bool includeInactive = false)
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db, includeInactive);
        string digits = LoyaltyCalculationService.NormalizePhoneNumber(query);
        var q = db.Customers.AsNoTracking().Where(x => includeInactive || x.IsActive);
        if (string.IsNullOrWhiteSpace(query)) return await q.OrderByDescending(x => x.Id).Take(50).ToListAsync();
        if (digits.Length > 0 && query.All(c => !char.IsLetter(c)))
        {
            int.TryParse(query, out int id);
            return await q.Where(x => x.PhoneNumber.StartsWith(digits) || x.Id == id).OrderBy(x => x.PhoneNumber).Take(50).ToListAsync();
        }
        // SQLite NOCASE не поддерживает русский регистр: для поиска имени сравниваем в .NET.
        var names = await q.ToListAsync(); return names.Where(x => x.Name.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase)).Take(50).ToList();
    }
    public async Task<List<LoyaltyTransaction>> HistoryAsync(int customerId, Loyalty.Core.Enums.TransactionType? type = null, bool giftsOnly = false)
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db);
        return await db.LoyaltyTransactions.AsNoTracking().Where(x => x.CustomerId == customerId && (type == null || x.TransactionType == type) && (!giftsOnly || x.TransactionType == Loyalty.Core.Enums.TransactionType.WelcomeGift || x.TransactionType == Loyalty.Core.Enums.TransactionType.BirthdayGift)).OrderByDescending(x => x.Id).Take(100).ToListAsync();
    }
    public async Task<Customer> AddAsync(string name, string rawPhone, int? birthDay = null, int? birthMonth = null, int? birthYear = null, string? note = null)
    {
        ValidateBirthday(birthDay,birthMonth,birthYear);
        if((note?.Length??0)>2000)throw new ArgumentException("Заметка: до 2000 символов.");
        string phone = LoyaltyCalculationService.NormalizePhoneNumber(rawPhone);
        if (!LoyaltyCalculationService.IsValidPhoneNumber(phone)) throw new ArgumentException("Введите 10 цифр номера без кода страны либо полный номер +7 / 8.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200) throw new ArgumentException("Имя: от 1 до 200 символов.");
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); var actor = await access.RequireAsync(db, permission: "register");
        if (await db.Customers.AnyAsync(x => x.PhoneNumber == phone)) throw new InvalidOperationException("Этот телефон уже есть в базе, в том числе среди неактивных клиентов.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var customer = new Customer { Name = name.Trim(), PhoneNumber = phone, RegistrationDate = clock.GetUtcNow().UtcDateTime, BirthDay = birthDay, BirthMonth = birthMonth, BirthYear = birthYear, Note = note };
        db.Customers.Add(customer); db.AuditEntries.Add(new AuditEntry { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = actor.Login, Action = $"Регистрация клиента: {customer.Name}, {phone}" });
        await db.SaveChangesAsync();
        var gifts=await db.MarketingSettings.SingleAsync();
        if(gifts.WelcomeEnabled) await LoyaltyOperationService.GrantGiftAsync(db,customer,gifts,await db.Settings.SingleAsync(),Loyalty.Core.Enums.TransactionType.WelcomeGift,0,clock.GetUtcNow().UtcDateTime,actor.Login,actor.Id);
        await db.SaveChangesAsync(); await transaction.CommitAsync(); return customer;
    }
    public async Task UpdateAsync(int id,string name,string rawPhone,string? note,int? day,int? month,int? year)
    {
        ValidateBirthday(day,month,year);string phone=LoyaltyCalculationService.NormalizePhoneNumber(rawPhone);
        if(!LoyaltyCalculationService.IsValidPhoneNumber(phone)||string.IsNullOrWhiteSpace(name)||name.Trim().Length>200||(note?.Length??0)>2000)throw new ArgumentException("Проверьте имя, телефон и длину заметки (до 2000 символов).");
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();var actor=await access.RequireAsync(db,true);
        if(await db.Customers.AnyAsync(x=>x.Id!=id&&x.PhoneNumber==phone))throw new InvalidOperationException("Телефон уже принадлежит другому клиенту.");
        var c=await db.Customers.FindAsync(id)??throw new InvalidOperationException("Клиент не найден.");
        c.Name=name.Trim();c.PhoneNumber=phone;c.Note=note;c.BirthDay=day;c.BirthMonth=month;c.BirthYear=year;
        db.AuditEntries.Add(new AuditEntry{Timestamp=clock.GetUtcNow().UtcDateTime,Actor=actor.Login,Action=$"Изменена карточка клиента #{id}"});await db.SaveChangesAsync();
    }
    private void ValidateBirthday(int? day,int? month,int? year)
    {
        if(day is null&&month is null&&year is null)return;
        if(day is null||month is null||month is <1 or >12||day<1||year is <1900 or >9999||day>DateTime.DaysInMonth(year??2000,month.Value))throw new ArgumentException("Укажите корректные день и месяц рождения; год необязателен.");
        if(year.HasValue&&new DateTime(year.Value,month.Value,day.Value)>clock.GetUtcNow().Date)throw new ArgumentException("Дата рождения не может быть в будущем.");
    }
    public async Task SetActiveAsync(int id, bool active)
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); var actor = await access.RequireAsync(db, true);
        var customer = await db.Customers.FindAsync(id) ?? throw new InvalidOperationException("Клиент не найден."); customer.IsActive = active;
        db.AuditEntries.Add(new AuditEntry { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = actor.Login, Action = $"Клиент #{id}: {(active ? "активирован" : "деактивирован")}" }); await db.SaveChangesAsync();
    }
}
