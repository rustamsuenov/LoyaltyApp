using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loyalty.Data.Migrations
{
    /// <inheritdoc />
    public partial class LegacyBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false, collation: "NOCASE"),
                    RegistrationDate = table.Column<long>(type: "INTEGER", nullable: false),
                    BonusBalance = table.Column<long>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.Id);
                    table.CheckConstraint("CK_Customers_BonusBalance", "typeof(BonusBalance) = 'integer' AND BonusBalance >= 0");
                    table.CheckConstraint("CK_Customers_Name", "length(trim(Name)) BETWEEN 1 AND 200");
                    table.CheckConstraint("CK_Customers_PhoneNumber", "length(PhoneNumber) BETWEEN 1 AND 15 AND PhoneNumber NOT GLOB '*[^0-9]*'");
                });

            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnPercent = table.Column<long>(type: "INTEGER", nullable: false),
                    BackupDirectory = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                    LastSuccessfulAutomaticBackupUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                    table.CheckConstraint("CK_Settings_BackupDirectory", "length(trim(BackupDirectory)) BETWEEN 1 AND 1024");
                    table.CheckConstraint("CK_Settings_EarnPercent", "typeof(EarnPercent) = 'integer' AND EarnPercent BETWEEN 0 AND 10000");
                    table.CheckConstraint("CK_Settings_SingleRow", "Id = 1");
                });

            migrationBuilder.CreateTable(
                name: "LoyaltyTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: false),
                    Timestamp = table.Column<long>(type: "INTEGER", nullable: false),
                    TransactionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false),
                    PurchaseAmount = table.Column<long>(type: "INTEGER", nullable: true),
                    BalanceAfter = table.Column<long>(type: "INTEGER", nullable: false),
                    Comment = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    RelatedTransactionId = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoyaltyTransactions", x => x.Id);
                    table.CheckConstraint("CK_Transactions_Amount", "typeof(Amount) = 'integer'");
                    table.CheckConstraint("CK_Transactions_BalanceAfter", "typeof(BalanceAfter) = 'integer' AND BalanceAfter >= 0");
                    table.CheckConstraint("CK_Transactions_NoSelfReference", "RelatedTransactionId IS NULL OR RelatedTransactionId <> Id");
                    table.CheckConstraint("CK_Transactions_PurchaseAmount", "PurchaseAmount IS NULL OR (typeof(PurchaseAmount) = 'integer' AND PurchaseAmount > 0)");
                    table.CheckConstraint("CK_Transactions_Reason", "TransactionType NOT IN (3, 4)\nOR (Comment IS NOT NULL AND length(trim(Comment)) > 0)");
                    table.CheckConstraint("CK_Transactions_Shape", "(TransactionType = 1 AND Amount >= 0 AND PurchaseAmount IS NOT NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 2 AND Amount < 0 AND RelatedTransactionId IS NULL)\nOR (TransactionType = 3 AND Amount <> 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 4 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoyaltyTransactions_LoyaltyTransactions_RelatedTransactionId",
                        column: x => x.RelatedTransactionId,
                        principalTable: "LoyaltyTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Settings",
                columns: new[] { "Id", "BackupDirectory", "EarnPercent", "LastSuccessfulAutomaticBackupUtc" },
                values: new object[] { 1, "Backups", 300L, null });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_PhoneNumber",
                table: "Customers",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_CustomerId_Timestamp_Id",
                table: "LoyaltyTransactions",
                columns: new[] { "CustomerId", "Timestamp", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_RelatedTransactionId",
                table: "LoyaltyTransactions",
                column: "RelatedTransactionId",
                unique: true,
                filter: "RelatedTransactionId IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoyaltyTransactions");

            migrationBuilder.DropTable(
                name: "Settings");

            migrationBuilder.DropTable(
                name: "Customers");
        }
    }
}
