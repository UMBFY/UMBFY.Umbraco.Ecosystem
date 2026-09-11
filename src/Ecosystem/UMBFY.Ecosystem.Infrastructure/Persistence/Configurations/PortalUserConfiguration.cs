using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class PortalUserConfiguration : IEntityTypeConfiguration<PortalUser>
{
    public void Configure(EntityTypeBuilder<PortalUser> builder)
    {
        builder.ToTable("PortalUsers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Email).HasMaxLength(PortalUser.EmailMaxLength).IsRequired();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.Property(x => x.DisplayName).HasMaxLength(PortalUser.DisplayNameMaxLength).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PasswordSalt).HasMaxLength(128).IsRequired();
        builder.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.FailedLoginCount).IsRequired();
    }
}

public sealed class PortalSecurityTokenConfiguration : IEntityTypeConfiguration<PortalSecurityToken>
{
    public void Configure(EntityTypeBuilder<PortalSecurityToken> builder)
    {
        builder.ToTable("PortalSecurityTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => new { x.UserId, x.Purpose, x.TokenHash });
        builder.HasOne(x => x.User)
            .WithMany(x => x.SecurityTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PortalAuthSessionConfiguration : IEntityTypeConfiguration<PortalAuthSession>
{
    public void Configure(EntityTypeBuilder<PortalAuthSession> builder)
    {
        builder.ToTable("PortalAuthSessions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RefreshTokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.RefreshTokenHash).IsUnique();
        builder.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.Property(x => x.UserAgent).HasMaxLength(512);
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.HasOne(x => x.User)
            .WithMany(x => x.AuthSessions)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
