using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class BillingAccountConfiguration : IEntityTypeConfiguration<BillingAccount>
{
    public void Configure(EntityTypeBuilder<BillingAccount> builder)
    {
        builder.ToTable("BillingAccounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LegalName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.BillingEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.Line1).HasMaxLength(200);
        builder.Property(x => x.Line2).HasMaxLength(200);
        builder.Property(x => x.City).HasMaxLength(100);
        builder.Property(x => x.Region).HasMaxLength(100);
        builder.Property(x => x.PostalCode).HasMaxLength(32);
        builder.Property(x => x.CountryCode).HasMaxLength(2);
        builder.Property(x => x.TaxId).HasMaxLength(64);
        builder.Property(x => x.TaxRegistrationType).HasMaxLength(32);
        builder.Property(x => x.TaxVerificationStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RowVersion).HasColumnType("BLOB");
        builder.HasIndex(x => x.OrganizationId).IsUnique();
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ProviderInvoiceReference).HasMaxLength(256);
        builder.Property(x => x.InvoiceNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.TaxJurisdiction).HasMaxLength(64);
        builder.Property(x => x.HostedInvoiceUrl).HasMaxLength(2048);
        builder.Property(x => x.ReceiptUrl).HasMaxLength(2048);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.SubscriptionId);
        builder.HasIndex(x => new { x.Provider, x.ProviderInvoiceReference })
            .IsUnique()
            .HasFilter("\"ProviderInvoiceReference\" IS NOT NULL");
        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Description).HasMaxLength(512).IsRequired();
        builder.HasIndex(x => x.InvoiceId);
    }
}

public sealed class PaymentRecordConfiguration : IEntityTypeConfiguration<PaymentRecord>
{
    public void Configure(EntityTypeBuilder<PaymentRecord> builder)
    {
        builder.ToTable("PaymentRecords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ProviderPaymentReference).HasMaxLength(256);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.FailureCategory).HasMaxLength(64);
        builder.Property(x => x.PaymentMethodBrand).HasMaxLength(32);
        builder.Property(x => x.PaymentMethodLast4).HasMaxLength(4);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => new { x.Provider, x.ProviderPaymentReference })
            .IsUnique()
            .HasFilter("\"ProviderPaymentReference\" IS NOT NULL");
    }
}

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ProviderRefundReference).HasMaxLength(256);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(512).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.PaymentId);
        builder.HasIndex(x => new { x.Provider, x.ProviderRefundReference })
            .IsUnique()
            .HasFilter("\"ProviderRefundReference\" IS NOT NULL");
    }
}

public sealed class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        builder.ToTable("CreditNotes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ProviderCreditNoteReference).HasMaxLength(256);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Reason).HasMaxLength(512);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => new { x.Provider, x.ProviderCreditNoteReference })
            .IsUnique()
            .HasFilter("\"ProviderCreditNoteReference\" IS NOT NULL");
    }
}

public sealed class DunningCaseConfiguration : IEntityTypeConfiguration<DunningCase>
{
    public void Configure(EntityTypeBuilder<DunningCase> builder)
    {
        builder.ToTable("DunningCases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.FailureCategory).HasMaxLength(64);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => new { x.SubscriptionId, x.Status });
    }
}

public sealed class BillingNotificationHookConfiguration : IEntityTypeConfiguration<BillingNotificationHook>
{
    public void Configure(EntityTypeBuilder<BillingNotificationHook> builder)
    {
        builder.ToTable("BillingNotificationHooks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.PayloadKey).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.PayloadKey).IsUnique();
        builder.HasIndex(x => x.OrganizationId);
    }
}
