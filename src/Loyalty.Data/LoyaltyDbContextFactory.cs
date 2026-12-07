using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Loyalty.Data;

// Только для dotnet ef; рабочую конфигурацию позже создаст DI в WPF.
public sealed class LoyaltyDbContextFactory : IDesignTimeDbContextFactory<LoyaltyDbContext>
{
    public LoyaltyDbContext CreateDbContext(string[] args)
    {
        string databasePath = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.Combine(Path.GetTempPath(), "Loyalty.Stage1.Design.db");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            DefaultTimeout = 30
        };

        var options = new DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseSqlite(connectionString.ToString())
            .Options;

        return new LoyaltyDbContext(options);
    }
}
