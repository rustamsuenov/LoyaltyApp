using Loyalty.Core.Models;
using Loyalty.Data.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loyalty.Data.Configurations;

internal sealed class LoyaltyTransactionConfiguration
    : IEntityTypeConfiguration<LoyaltyTransaction>
{
    public void Configure(EntityTypeBuilder<LoyaltyTransaction> b)
    {
        b.ToTable("LoyaltyTransactions", t =>
        {
            t.HasCheckConstraint("CK_Transactions_Amount", "typeof(Amount) = 'integer'");
            t.HasCheckConstraint("CK_Transactions_BalanceAfter",
                "typeof(BalanceAfter) = 'integer' AND BalanceAfter >= 0");
            t.HasCheckConstraint("CK_Transactions_PurchaseAmount",
                "PurchaseAmount IS NULL OR (typeof(PurchaseAmount) = 'integer' AND PurchaseAmount > 0)");
            t.HasCheckConstraint("CK_Transactions_Shape", """
                (TransactionType = 1 AND Amount >= 0 AND PurchaseAmount IS NOT NULL AND RelatedTransactionId IS NULL)
                OR (TransactionType = 2 AND Amount < 0 AND RelatedTransactionId IS NULL)
                OR (TransactionType = 3 AND Amount <> 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)
                OR (TransactionType = 4 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NOT NULL)
                OR (TransactionType = 5 AND Amount < 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)
                OR (TransactionType IN (6,7) AND Amount > 0 AND PurchaseAmount IS NULL AND RelatedTransactionId IS NULL)
                """);
            t.HasCheckConstraint("CK_Transactions_NoSelfReference",
                "RelatedTransactionId IS NULL OR RelatedTransactionId <> Id");
            t.HasCheckConstraint("CK_Transactions_Reason", """
                TransactionType NOT IN (3, 4)
                OR (Comment IS NOT NULL AND length(trim(Comment)) > 0)
                """);
        });

        b.HasIndex(x => x.OperationId).IsUnique().HasFilter("OperationId IS NOT NULL");
        b.Property(x => x.EarnPercentSnapshot).HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.CampaignMultiplier).HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.HasKey(x => x.Id);
        b.Property(x => x.Timestamp)
            .HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.Property(x => x.TransactionType).HasConversion<int>();
        b.Property(x => x.Amount)
            .HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        b.Property(x => x.BalanceAfter)
            .HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        // EF Core не передает null конвертеру: nullable-свойство поддерживается.
        b.Property(x => x.PurchaseAmount)
            .HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.Property(x => x.Comment).HasMaxLength(2000);

        b.HasOne(x => x.Customer).WithMany(x => x.Transactions)
            .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RelatedTransaction).WithMany()
            .HasForeignKey(x => x.RelatedTransactionId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.CustomerId, x.Timestamp, x.Id })
            .IsDescending(false, true, true);
        b.HasIndex(x => x.RelatedTransactionId).IsUnique()
            .HasFilter("RelatedTransactionId IS NOT NULL");
    }
}
