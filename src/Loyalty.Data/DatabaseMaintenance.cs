using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Loyalty.Data;

public static class DatabaseMaintenance
{
    public static string ConnectionString(string path) => new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(path), ForeignKeys = true, Pooling = false, DefaultTimeout = 30 }.ToString();
    public static LoyaltyDbContext OpenContext(string path) => new(new DbContextOptionsBuilder<LoyaltyDbContext>().UseSqlite(ConnectionString(path)).Options);
    public static async Task CheckAsync(string path)
    {
        await using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(path), Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        await c.OpenAsync();
        await using var cmd = c.CreateCommand(); cmd.CommandText = "PRAGMA integrity_check";
        if ((string?)await cmd.ExecuteScalarAsync() != "ok") throw new InvalidOperationException("Резервная копия не прошла проверку целостности.");
        cmd.CommandText = "PRAGMA foreign_key_check";
        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync()) throw new InvalidOperationException("Нарушена целостность связей базы.");
    }
    public static async Task<string> SnapshotAsync(string connectionString, string directory, string purpose)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"loyalty_{purpose}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.db");
        await using (var c = new SqliteConnection(connectionString))
        {
            await c.OpenAsync(); await using var cmd = c.CreateCommand();
            cmd.CommandText = "VACUUM INTO $path"; cmd.Parameters.AddWithValue("$path", path); await cmd.ExecuteNonQueryAsync();
        }
        await CheckAsync(path); return path;
    }
    public static async Task InitializeAsync(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        if (!File.Exists(path))
        {
            string fresh = path + ".new-" + Guid.NewGuid().ToString("N");
            await using (var db = OpenContext(fresh)) await db.Database.MigrateAsync();
            await ValidateCurrentAsync(fresh); File.Move(fresh, path); return;
        }
        await CheckAsync(path);
        bool legacy;
        await using (var c = new SqliteConnection(ConnectionString(path)))
        {
            await c.OpenAsync(); legacy = !await HasTable(c, "__EFMigrationsHistory");
        }
        await using (var db = OpenContext(path))
        {
            if (!legacy && !(await db.Database.GetPendingMigrationsAsync()).Any()) { await ValidateCurrentAsync(path); return; }
        }
        string backups = Path.Combine(Path.GetDirectoryName(path)!, "Backups");
        string safety = await SnapshotAsync(ConnectionString(path), backups, "before_upgrade");
        string stage = path + ".upgrade-" + Guid.NewGuid().ToString("N");
        File.Copy(safety, stage);
        try
        {
            var originalSchema = await OriginalColumnsAsync(stage);
            string before = await ExistingRowsHash(stage, originalSchema);
            if (legacy) await AdoptLegacyAsync(stage);
            await using (var db = OpenContext(stage)) await db.Database.MigrateAsync();
            if (before != await ExistingRowsHash(stage, originalSchema)) throw new InvalidOperationException("Обновление изменило исходные данные. Рабочая база сохранена.");
            await ValidateCurrentAsync(stage); Replace(stage, path);
        }
        catch (Exception ex) { throw new InvalidOperationException($"Обновление не выполнено. Исходная база не заменена. Проверенная копия: {safety}", ex); }
        finally { if (File.Exists(stage)) File.Delete(stage); }
    }
    private static async Task AdoptLegacyAsync(string path)
    {
        string reference = path + ".reference";
        try
        {
            string baseline;
            await using (var db = OpenContext(reference))
            {
                baseline = db.Database.GetMigrations().First();
                await db.GetService<IMigrator>().MigrateAsync(baseline);
            }
            await using var source = new SqliteConnection(ConnectionString(path)); await source.OpenAsync();
            await using var expected = new SqliteConnection(ConnectionString(reference)); await expected.OpenAsync();
            foreach (string table in new[] { "Customers", "LoyaltyTransactions", "Settings" })
            {
                foreach (string pragma in new[] { "table_info", "foreign_key_list" })
                    if (await QueryText(source, $"PRAGMA {pragma}('{table}')") != await QueryText(expected, $"PRAGMA {pragma}('{table}')"))
                        throw new InvalidOperationException($"Неизвестная старая схема таблицы {table}. Нужна проверка разработчиком.");
            }
            // Проверить сохранность уникальных индексов старой схемы (телефон и ссылка отмены).
            string indexSql = "SELECT name,sql FROM sqlite_master WHERE type='index' AND sql IS NOT NULL AND tbl_name IN ('Customers','LoyaltyTransactions','Settings') ORDER BY name";
            if (await QueryText(source, indexSql) != await QueryText(expected, indexSql))
                throw new InvalidOperationException("Индексы старой базы отличаются от ожидаемых. Автоматическое обновление остановлено.");
            // Не принимать неизвестные пользовательские таблицы и программируемые изменения схемы.
            string objects = await QueryText(source, "SELECT type,name FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' AND type IN ('table','view','trigger') ORDER BY name");
            string expectedObjects = await QueryText(expected, "SELECT type,name FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EF%' AND type IN ('table','view','trigger') ORDER BY name");
            if (objects != expectedObjects) throw new InvalidOperationException("Неизвестные объекты старой схемы. Автоматическое обновление остановлено.");
            await using var cmd = source.CreateCommand();
            cmd.CommandText = "CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY, ProductVersion TEXT NOT NULL); INSERT INTO __EFMigrationsHistory VALUES ($id, '10.0.12');";
            cmd.Parameters.AddWithValue("$id", baseline); await cmd.ExecuteNonQueryAsync();
        }
        finally { if (File.Exists(reference)) File.Delete(reference); }
    }
    public static async Task ValidateCurrentAsync(string path)
    {
        await CheckAsync(path);
        await using var db = OpenContext(path);
        var known = db.Database.GetMigrations().ToArray();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (!known.SequenceEqual(applied)) throw new InvalidOperationException("Версия базы не поддерживается этой программой.");
        if (await db.Settings.CountAsync() != 1) throw new InvalidOperationException("Отсутствуют настройки магазина.");
        // SQL сравнивает целые единицы бонусов без потерь decimal.
        await db.Database.OpenConnectionAsync();
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Customers c WHERE c.BonusBalance <> COALESCE((SELECT SUM(Remaining) FROM BonusLots l WHERE l.CustomerId=c.Id),0)";
        if (Convert.ToInt64(await cmd.ExecuteScalarAsync()) != 0) throw new InvalidOperationException("Баланс не совпадает с остатками партий.");
    }
    public static async Task AutomaticBackupAsync(string path)
    {
        string dir = Path.Combine(Path.GetDirectoryName(path)!, "Backups"); Directory.CreateDirectory(dir);
        string pattern = $"loyalty_auto_{DateTime.UtcNow:yyyyMMdd}_*.db";
        foreach (var previous in Directory.GetFiles(dir, pattern))
        {
            try { await CheckAsync(previous); return; } catch (Exception ex) when (ex is SqliteException or InvalidOperationException) { /* Создать новую проверенную копию. */ }
        }
        await SnapshotAsync(ConnectionString(path), dir, "auto");
    }
    public static async Task<string> RestoreAsync(string sourcePath, string livePath, string actor = "Система")
    {
        if (Path.GetFullPath(sourcePath).Equals(Path.GetFullPath(livePath), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Выберите резервную копию, а не рабочую базу.");
        // Проверяется и обновляется отдельный снимок; выбранный файл не меняется.
        string stage = livePath + ".restore-" + Guid.NewGuid().ToString("N");
        string directory = Path.GetDirectoryName(livePath)!;
        string stagedSnapshot = await SnapshotAsync(new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(sourcePath), Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString(), directory, "restore_input");
        File.Move(stagedSnapshot, stage);
        try
        {
            await InitializeAsync(stage); await ValidateCurrentAsync(stage);
            await using (var restored = OpenContext(stage))
            {
                restored.AuditEntries.Add(new Loyalty.Core.Models.AuditEntry { Timestamp = DateTime.UtcNow, Actor = actor, Action = "Восстановление базы из копии: " + Path.GetFileName(sourcePath) });
                await restored.SaveChangesAsync();
            }
            string emergency = await SnapshotAsync(ConnectionString(livePath), Path.Combine(directory, "Backups"), "before_restore");
            Replace(stage, livePath); return emergency;
        }
        finally { if (File.Exists(stage)) File.Delete(stage); }
    }
    private static void Replace(string stage, string live)
    {
        SqliteConnection.ClearAllPools();
        // Все подключения закрыты; приложение удерживает эксклюзивный lock-файл на весь сеанс.
        if (File.Exists(live + "-wal") || File.Exists(live + "-shm")) throw new InvalidOperationException("У базы остались WAL-файлы. Закройте другие программы, использующие базу, и повторите запуск.");
        File.Move(stage, live, true);
    }
    private static async Task<bool> HasTable(SqliteConnection c, string name)
    {
        await using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$name"; cmd.Parameters.AddWithValue("$name", name);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    }
    private static async Task<Dictionary<string,string[]>> OriginalColumnsAsync(string path)
    {
        await using var c=new SqliteConnection(ConnectionString(path));await c.OpenAsync();
        var tables=new List<string>();
        await using(var cmd=c.CreateCommand()) {cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EF%' ORDER BY name";await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())tables.Add(r.GetString(0));}
        var result=new Dictionary<string,string[]>();
        foreach(var table in tables) {await using var cmd=c.CreateCommand();cmd.CommandText=$"PRAGMA table_info({Quote(table)})";await using var r=await cmd.ExecuteReaderAsync();var columns=new List<string>();while(await r.ReadAsync())columns.Add(r.GetString(1));result[table]=columns.ToArray();}
        return result;
    }
    private static string Quote(string name)=>"\""+name.Replace("\"","\"\"")+"\"";
    private static async Task<string> ExistingRowsHash(string path,Dictionary<string,string[]> schema)
    {
        await using var c=new SqliteConnection(ConnectionString(path));await c.OpenAsync();
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(var table in schema.OrderBy(x=>x.Key))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(table.Key));
            string sql=$"SELECT {string.Join(",",table.Value.Select(Quote))} FROM {Quote(table.Key)} ORDER BY {Quote(table.Value.Contains("Id")?"Id":table.Value[0])}";
            hash.AppendData(Encoding.UTF8.GetBytes(await QueryText(c,sql)));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    private static async Task<string> QueryText(SqliteConnection c, string sql)
    {
        await using var cmd = c.CreateCommand(); cmd.CommandText = sql; await using var r = await cmd.ExecuteReaderAsync();
        var rows = new List<object[]>(); while (await r.ReadAsync()) { var values = new object[r.FieldCount]; r.GetValues(values); rows.Add(values); }
        return System.Text.Json.JsonSerializer.Serialize(rows);
    }
}
