using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class EntitlementAssignmentConfiguration : IEntityTypeConfiguration<EntitlementAssignment>
{
    public void Configure(EntityTypeBuilder<EntitlementAssignment> builder)
    {
        builder.ToTable("EntitlementAssignments");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.EntitlementId, x.InstallationId }).IsUnique();
        builder.HasIndex(x => x.OrganizationId);
    }
}
