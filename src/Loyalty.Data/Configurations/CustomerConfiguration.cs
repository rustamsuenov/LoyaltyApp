using Loyalty.Core.Models;
using Loyalty.Data.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loyalty.Data.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("Customers", t =>
        {
            t.HasCheckConstraint("CK_Customers_Name",
                "length(trim(Name)) BETWEEN 1 AND 200");
            t.HasCheckConstraint("CK_Customers_PhoneNumber",
                "length(PhoneNumber) BETWEEN 1 AND 15 AND PhoneNumber NOT GLOB '*[^0-9]*'");
            t.HasCheckConstraint("CK_Customers_BonusBalance",
                "typeof(BonusBalance) = 'integer' AND BonusBalance >= 0");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.PhoneNumber).HasMaxLength(15)
            .UseCollation("NOCASE").IsRequired();
        b.HasIndex(x => x.PhoneNumber).IsUnique();
        b.Property(x => x.RegistrationDate)
            .HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.Property(x => x.BonusBalance)
            .HasConversion(new ScaledDecimalConverter(1m))
            .HasColumnType("INTEGER").IsConcurrencyToken();
        b.Property(x => x.IsActive).IsRequired();
        b.Property(x => x.Note).HasMaxLength(2000);
    }
}
