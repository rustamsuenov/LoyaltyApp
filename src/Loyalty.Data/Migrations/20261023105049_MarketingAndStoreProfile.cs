using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loyalty.Data.Migrations
{
    /// <inheritdoc />
    public partial class MarketingAndStoreProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // EF перестраивает таблицу; защита восстанавливается следующей миграцией на том же подготовительном снимке.
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS LoyaltyTransactions_NoDelete;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS LoyaltyTransactions_NoUpdate;");
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions");

            migrationBuilder.AddColumn<int>(
                name: "CampaignId",
                table: "LoyaltyTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CampaignMultiplier",
                table: "LoyaltyTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CampaignName",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CampaignSnapshot",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GiftOccasionYear",
                table: "LoyaltyTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GiftRulesSnapshot",
                table: "LoyaltyTransactions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BirthDay",
                table: "Customers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BirthMonth",
                table: "Customers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BirthYear",
                table: "Customers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Campaigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    StartsAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    EndsAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    UtcOffsetMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    Multiplier = table.Column<long>(type: "INTEGER", nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campaigns", x => x.Id);
                    table.CheckConstraint("CK_Campaign_Dates", "StartsAtUtc < EndsAtUtc");
                    table.CheckConstraint("CK_Campaign_Multiplier", "Multiplier BETWEEN 100 AND 1000");
                });

            migrationBuilder.CreateTable(
                name: "GiftClaims",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    OccasionYear = table.Column<int>(type: "INTEGER", nullable: false),
                    TransactionId = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GiftClaims", x => x.Id);
                    table.CheckConstraint("CK_GiftClaim_Kind", "(Kind=6 AND OccasionYear=0) OR (Kind=7 AND OccasionYear BETWEEN 1900 AND 9999)");
                    table.ForeignKey(
                        name: "FK_GiftClaims_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GiftClaims_LoyaltyTransactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "LoyaltyTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarketingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    WelcomeEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    WelcomeAmount = table.Column<long>(type: "INTEGER", nullable: false),
                    WelcomeDays = table.Column<int>(type: "INTEGER", nullable: true),
                    BirthdayEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    BirthdayAmount = table.Column<long>(type: "INTEGER", nullable: false),
                    BirthdayDays = table.Column<int>(type: "INTEGER", nullable: true),
                    BirthdayEnabledSinceUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketingSettings", x => x.Id);
                    table.CheckConstraint("CK_Gift_Amounts", "WelcomeAmount BETWEEN 1 AND 1000000 AND BirthdayAmount BETWEEN 1 AND 1000000");
                    table.CheckConstraint("CK_Gift_Days", "(WelcomeDays IS NULL OR WelcomeDays BETWEEN 1 AND 36500) AND (BirthdayDays IS NULL OR BirthdayDays BETWEEN 1 AND 36500)");
                    table.CheckConstraint("CK_Marketing_Single", "Id=1");
                });

            migrationBuilder.CreateTable(
                name: "StoreProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    StoreName = table.Column<string>(type: "TEXT", nullable: false),
                    BonusUnit = table.Column<string>(type: "TEXT", nullable: false),
                    AccentKey = table.Column<string>(type: "TEXT", nullable: false),
                    Logo = table.Column<byte[]>(type: "BLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreProfiles", x => x.Id);
                    table.CheckConstraint("CK_Profile_Single", "Id=1");
                    table.CheckConstraint("CK_Profile_Text", "length(trim(StoreName)) BETWEEN 1 AND 100 AND length(trim(BonusUnit)) BETWEEN 1 AND 30");
                });

            migrationBuilder.InsertData(
                table: "MarketingSettings",
                columns: new[] { "Id", "BirthdayAmount", "BirthdayDays", "BirthdayEnabled", "BirthdayEnabledSinceUtc", "WelcomeAmount", "WelcomeDays", "WelcomeEnabled" },
                values: new object[] { 1, 500L, 14, false, null, 200L, 30, false });

            migrationBuilder.InsertData(
                table: "StoreProfiles",
                columns: new[] { "Id", "AccentKey", "BonusUnit", "Logo", "StoreName" },
                values: new object[] { 1, "forest", "бонусов", null, "Мой магазин" });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyTransactions_CampaignId",
                table: "LoyaltyTransactions",
                column: "CampaignId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Shape",
                table: "LoyaltyTransactions",
                sql: "(TransactionType = 1 AND Amount >= 0 AND PurchaseAmount IS NOT NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 2 AND Amount < 0 AND RelatedTransactionId IS NULL)\nOR (TransactionType = 3 AND Amount <> 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType = 4 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NOT NULL)\nOR (TransactionType = 5 AND Amount < 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)\nOR (TransactionType IN (6,7) AND Amount > 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_GiftClaims_CustomerId_Kind_OccasionYear",
                table: "GiftClaims",
                columns: new[] { "CustomerId", "Kind", "OccasionYear" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GiftClaims_TransactionId",
                table: "GiftClaims",
                column: "TransactionId");

            migrationBuilder.AddForeignKey(
                name: "FK_LoyaltyTransactions_Campaigns_CampaignId",
                table: "LoyaltyTransactions",
                column: "CampaignId",
                principalTable: "Campaigns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Откат версии выполняется восстановлением резервной копии.");
        }
    }
}
