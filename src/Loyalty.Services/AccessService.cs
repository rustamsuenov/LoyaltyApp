using System.Security.Cryptography;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Services;

public sealed class AccessService(IDbContextFactory<LoyaltyDbContext> factory, DatabaseGate gate, TimeProvider clock)
{
    private int? currentId;
    public string CurrentName { get; private set; } = "";
    public bool IsAdmin { get; private set; }
    public void Logout() { currentId = null; CurrentName = ""; IsAdmin = false; }
    public async Task<bool> NeedsSetupAsync()
    {
        await using var db = await factory.CreateDbContextAsync(); return !await db.Users.AnyAsync();
    }
    public async Task BootstrapAsync(string login, string password)
    {
        using var lease = await gate.EnterAsync();
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Users.AnyAsync()) throw new InvalidOperationException("Администратор уже создан.");
        var user = MakeUser(login, password, true); db.Users.Add(user);
        db.AuditEntries.Add(new AuditEntry { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = user.Login, Action = "Создан первый администратор" });
        await db.SaveChangesAsync();
    }
    public async Task LoginAsync(string login, string password)
    {
        using var lease = await gate.EnterAsync(); Logout();
        await using var db = await factory.CreateDbContextAsync();
        var normalized = login.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedLogin == normalized);
        var now = clock.GetUtcNow().UtcDateTime;
        if (user is null || !user.IsActive || user.LockedUntilUtc > now)
            throw new InvalidOperationException("Вход не выполнен. Проверьте данные или повторите через 5 минут.");
        if (!Verify(password, user.PasswordHash))
        {
            user.FailedAttempts++;
            if (user.FailedAttempts >= 5) { user.LockedUntilUtc = now.AddMinutes(5); user.FailedAttempts = 0; }
            db.AuditEntries.Add(new AuditEntry { Timestamp = now, Actor = user.Login, Action = "Неудачная попытка входа" });
            await db.SaveChangesAsync();
            throw new InvalidOperationException("Вход не выполнен. Проверьте данные или повторите через 5 минут.");
        }
        user.FailedAttempts = 0; user.LockedUntilUtc = null;
        db.AuditEntries.Add(new AuditEntry { Timestamp = now, Actor = user.Login, Action = "Вход в программу" });
        await db.SaveChangesAsync(); currentId = user.Id; CurrentName = user.Login; IsAdmin = user.IsAdmin;
    }
    public async Task<Employee> RequireAsync(LoyaltyDbContext db, bool admin = false, string? permission = null)
    {
        var user = currentId is null ? null : await db.Users.FindAsync(currentId.Value);
        if (user is null || !user.IsActive || (admin && !user.IsAdmin) ||
            (!user.IsAdmin && ((permission == "earn" && !user.CanEarn) || (permission == "redeem" && !user.CanRedeem) || (permission == "register" && !user.CanRegister))))
            throw new UnauthorizedAccessException("Недостаточно прав. Войдите под учётной записью с нужным разрешением.");
        return user;
    }
    public async Task<List<Employee>> ListAsync()
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await RequireAsync(db, true);
        return await db.Users.AsNoTracking().OrderBy(x => x.Login).ToListAsync();
    }
    public async Task SaveUserAsync(int? id, string login, string? password, bool admin, bool active, bool earn, bool redeem, bool register)
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync();
        var actor = await RequireAsync(db, true);
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = id is null ? MakeUser(login, password ?? "", admin) : await db.Users.FindAsync(id) ?? throw new InvalidOperationException("Сотрудник не найден.");
        ValidateLogin(login);
        if (id is not null && user.IsAdmin && user.IsActive && (!admin || !active) && !await db.Users.AnyAsync(x => x.Id != user.Id && x.IsAdmin && x.IsActive))
            throw new InvalidOperationException("Нельзя отключить последнего администратора.");
        if (id == currentId && (!active || !admin)) throw new InvalidOperationException("Нельзя отключить или понизить собственную учётную запись в текущем сеансе.");
        user.Login = login.Trim(); user.NormalizedLogin = user.Login.ToUpperInvariant();
        if (id is not null && !string.IsNullOrEmpty(password)) user.PasswordHash = Hash(password);
        user.IsAdmin = admin; user.IsActive = active; user.CanEarn = earn; user.CanRedeem = redeem; user.CanRegister = register;
        if (id is null) db.Users.Add(user);
        db.AuditEntries.Add(new AuditEntry { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = actor.Login, Action = $"Изменена учётная запись: {user.Login}; администратор={admin}; активна={active}; начисление={earn}; списание={redeem}; регистрация={register}" });
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    private static Employee MakeUser(string login, string password, bool admin)
    {
        ValidateLogin(login); return new Employee { Login = login.Trim(), NormalizedLogin = login.Trim().ToUpperInvariant(), PasswordHash = Hash(password), IsAdmin = admin };
    }
    private static void ValidateLogin(string login)
    {
        if (string.IsNullOrWhiteSpace(login) || login.Trim().Length > 80) throw new ArgumentException("Логин: от 1 до 80 символов.");
    }
    public static string Hash(string password)
    {
        if (password.Length < 10 || password.Length > 256) throw new ArgumentException("Пароль: от 10 до 256 символов.");
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256$600000${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }
    public static bool Verify(string password, string stored)
    {
        if (password.Length > 256) return false;
        try {
            var p = stored.Split('$');
            if (p.Length != 4 || p[0] != "pbkdf2-sha256" || p[1] != "600000") return false;
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(p[2]), 600_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(p[3]));
        } catch (FormatException) { return false; }
    }
}
