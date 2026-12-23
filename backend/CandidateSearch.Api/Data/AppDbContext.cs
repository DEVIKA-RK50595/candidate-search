using CandidateSearch.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CandidateSearch.Api.Data;

public sealed class AppDbContext : DbContext
{
    private readonly Guid? _currentTenantId;

    public AppDbContext(DbContextOptions<AppDbContext> options, Guid? currentTenantId = null)
        : base(options)
    {
        _currentTenantId = currentTenantId;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Candidate> Candidates => Set<Candidate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Name).HasMaxLength(120).IsRequired();
            entity.Property(t => t.Slug).HasMaxLength(80).IsRequired();
            entity.HasIndex(t => t.Slug).IsUnique();
        });

        modelBuilder.Entity<Candidate>(entity =>
        {
            entity.ToTable("candidates");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Email).HasMaxLength(255).IsRequired();
            entity.Property(c => c.PasswordHash).IsRequired();
            entity.Property(c => c.FullName).HasMaxLength(150).IsRequired();
            entity.Property(c => c.Gender).HasMaxLength(30).IsRequired();
            entity.Property(c => c.Location).HasMaxLength(120).IsRequired();
            entity.Property(c => c.Education).HasMaxLength(40).IsRequired();

            entity.HasOne(c => c.Tenant)
                  .WithMany(t => t.Candidates)
                  .HasForeignKey(c => c.TenantId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => new { c.TenantId, c.Email })
                  .IsUnique()
                  .HasDatabaseName("ux_candidates_tenant_email");

            entity.HasIndex(c => new { c.TenantId, c.CreatedAt, c.Id })
                  .IsDescending(false, true, true)
                  .HasDatabaseName("ix_candidates_tenant_created");

            entity.HasIndex(c => new { c.TenantId, c.Education })
                  .HasDatabaseName("ix_candidates_tenant_education");

            entity.HasIndex(c => new { c.TenantId, c.Location })
                  .HasDatabaseName("ix_candidates_tenant_location");

            entity.HasIndex(c => new { c.TenantId, c.DateOfBirth })
                  .HasDatabaseName("ix_candidates_tenant_dob");

            entity.HasIndex(c => new { c.TenantId, c.LastLoginAt })
      .HasFilter("\"LastLoginAt\" IS NOT NULL")
      .HasDatabaseName("ix_candidates_tenant_last_login");

            // Global query filter for multi-tenancy (Task 14)
            entity.HasQueryFilter(c => !_currentTenantId.HasValue || c.TenantId == _currentTenantId.Value);
        });
    }
}