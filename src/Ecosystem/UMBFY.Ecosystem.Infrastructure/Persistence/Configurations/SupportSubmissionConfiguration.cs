using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class SupportSubmissionConfiguration : IEntityTypeConfiguration<SupportSubmission>
{
    public void Configure(EntityTypeBuilder<SupportSubmission> builder)
    {
        builder.ToTable("SupportSubmissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PackageId).HasMaxLength(128);
        builder.Property(x => x.PackageVersion).HasMaxLength(64);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.AssignedOperatorId);
        builder.Property(x => x.AssignedUtc);
        builder.HasIndex(x => x.AssignedOperatorId);
        builder.HasIndex(x => new { x.InstallationId, x.ClientSubmissionId }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.ClientSubmissionId });
        builder.HasOne(x => x.Installation)
            .WithMany()
            .HasForeignKey(x => x.InstallationId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Attachments)
            .WithOne(x => x.Submission)
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
