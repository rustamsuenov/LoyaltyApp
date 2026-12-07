using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loyalty.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreserveLegacyBalances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO BonusLots (CustomerId, EarnTransactionId, OriginalAmount, Remaining, EarnedAtUtc, ExpiresAtUtc, UtcOffsetMinutes, IsLegacy)
                SELECT Id, NULL, BonusBalance, BonusBalance, RegistrationDate, NULL, 300, 1 FROM Customers WHERE BonusBalance > 0;
                """);
            foreach (var table in new[] { "LoyaltyTransactions", "BonusAllocations", "AuditEntries", "SettingsChanges" })
            {
                migrationBuilder.Sql($"CREATE TRIGGER {table}_NoDelete BEFORE DELETE ON {table} BEGIN SELECT RAISE(ABORT, 'История защищена от удаления'); END;");
                migrationBuilder.Sql($"CREATE TRIGGER {table}_NoUpdate BEFORE UPDATE ON {table} BEGIN SELECT RAISE(ABORT, 'История защищена от изменения'); END;");
            }
            migrationBuilder.Sql("CREATE TRIGGER Customers_NoDelete BEFORE DELETE ON Customers BEGIN SELECT RAISE(ABORT, 'Используйте деактивацию клиента'); END;");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Откат версии выполняется восстановлением резервной копии, а не удалением данных.");

        }
    }
}
