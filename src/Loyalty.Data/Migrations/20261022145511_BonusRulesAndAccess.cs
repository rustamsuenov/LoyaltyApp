using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loyalty.Data.Migrations
{
    /// <inheritdoc />
    public partial class BonusRulesAndAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions");

            migrationBuilder.AddColumn<int>(
                name: "ExpirationDays",
                table: "Settings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MaxRedeemPercent",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "UtcOffsetMinutes",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Actor",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "EarnPercentSnapshot",
                table: "LoyaltyTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmployeeId",
                table: "LoyaltyTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperationId",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestHash",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuditEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Timestamp = table.Column<long>(type: "INTEGER", nullable: false),
                    Actor = table.Column<string>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BonusLots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnTransactionId = table.Column<long>(type: "INTEGER", nullable: true),
                    OriginalAmount = table.Column<long>(type: "INTEGER", nullable: false),
                    Remaining = table.Column<long>(type: "INTEGER", nullable: false),
                    EarnedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UtcOffsetMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    IsLegacy = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BonusLots", x => x.Id);
                    table.CheckConstraint("CK_Lots_Remaining", "typeof(Remaining)='integer' AND typeof(OriginalAmount)='integer' AND OriginalAmount > 0 AND Remaining BETWEEN 0 AND OriginalAmount");
                    table.ForeignKey(
                        name: "FK_BonusLots_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BonusLots_LoyaltyTransactions_EarnTransactionId",
                        column: x => x.EarnTransactionId,
                        principalTable: "LoyaltyTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SettingsChanges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Timestamp = table.Column<long>(type: "INTEGER", nullable: false),
                    Actor = table.Column<string>(type: "TEXT", nullable: false),
                    Summary = table.Column<string>(type: "TEXT", nullable: false),
                    BeforeJson = table.Column<string>(type: "TEXT", nullable: false),
                    AfterJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettingsChanges", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Login = table.Column<string>(type: "TEXT", nullable: false),
                    NormalizedLogin = table.Column<string>(type: "TEXT", nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    IsAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CanEarn = table.Column<bool>(type: "INTEGER", nullable: false),
                    CanRedeem = table.Column<bool>(type: "INTEGER", nullable: false),
                    CanRegister = table.Column<bool>(type: "INTEGER", nullable: false),
                    FailedAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    LockedUntilUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BonusAllocations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TransactionId = table.Column<long>(type: "INTEGER", nullable: false),
                    LotId = table.Column<long>(type: "INTEGER", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BonusAllocations", x => x.Id);
                    table.CheckConstraint("CK_Allocations_Amount", "typeof(Amount)='integer' AND Amount > 0");
                    table.ForeignKey(
                        name: "FK_BonusAllocations_BonusLots_LotId",
                        column: x => x.LotId,
                        principalTable: "BonusLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BonusAllocations_LoyaltyTransactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "LoyaltyTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Settings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ExpirationDays", "MaxRedeemPercent", "UtcOffsetMinutes" },
                values: new object[] { null, 10000L, 300 });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Settings_Expiry",
                table: "Settings",
                sql: "ExpirationDays IS NULL OR ExpirationDays BETWEEN 1 AND 36500");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Settings_Redeem",
                table: "Settings",
                sql: "MaxRedeemPercent BETWEEN 0 AND 10000");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Settings_Zone",
                table: "Settings",
                sql: "UtcOffsetMinutes BETWEEN -720 AND 840 AND UtcOffsetMinutes % 15 = 0");

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_EmployeeId",
                table: "LoyaltyTransactions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_OperationId",
                table: "LoyaltyTransactions",
                column: "OperationId",
                unique: true,
                filter: "OperationId IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions",
                sql: "(TransactionType = 1 AND Amount >= 0 AND PurchaseAmount IS NOT NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 2 AND Amount < 0 AND RelatedTransactionId IS NULL)\nOR (TransactionType = 3 AND Amount <> 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 4 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NOT NULL)\nOR (TransactionType = 5 AND Amount < 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_BonusAllocations_LotId",
                table: "BonusAllocations",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_BonusAllocations_TransactionId_LotId",
                table: "BonusAllocations",
                columns: new[] { "TransactionId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BonusLots_CustomerId_ExpiresAtUtc",
                table: "BonusLots",
                columns: new[] { "CustomerId", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BonusLots_EarnTransactionId",
                table: "BonusLots",
                column: "EarnTransactionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedLogin",
                table: "Users",
                column: "NormalizedLogin",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_LoyaltyTransactions_Users_EmployeeId",
                table: "LoyaltyTransactions",
                column: "EmployeeId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LoyaltyTransactions_Users_EmployeeId",
                table: "LoyaltyTransactions");

            migrationBuilder.DropTable(
                name: "AuditEntries");

            migrationBuilder.DropTable(
                name: "BonusAllocations");

            migrationBuilder.DropTable(
                name: "SettingsChanges");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "BonusLots");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Settings_Expiry",
                table: "Settings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Settings_Redeem",
                table: "Settings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Settings_Zone",
                table: "Settings");

            migrationBuilder.DropIndex(
                name: "IX_LoyaltyTransactions_EmployeeId",
                table: "LoyaltyTransactions");

            migrationBuilder.DropIndex(
                name: "IX_LoyaltyTransactions_OperationId",
                table: "LoyaltyTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions");

            migrationBuilder.DropColumn(
                name: "ExpirationDays",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "MaxRedeemPercent",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "UtcOffsetMinutes",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "Actor",
                table: "LoyaltyTransactions");

            migrationBuilder.DropColumn(
                name: "EarnPercentSnapshot",
                table: "LoyaltyTransactions");

            migrationBuilder.DropColumn(
                name: "EmployeeId",
                table: "LoyaltyTransactions");

            migrationBuilder.DropColumn(
                name: "OperationId",
                table: "LoyaltyTransactions");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "LoyaltyTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions",
                sql: "(TransactionType = 1 AND Amount >= 0 AND PurchaseAmount IS NOT NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 2 AND Amount < 0 AND RelatedTransactionId IS NULL)\nOR (TransactionType = 3 AND Amount <> 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 4 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NOT NULL)");
        }
    }
}
