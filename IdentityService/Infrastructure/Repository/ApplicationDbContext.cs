using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IdentityService.Infrastructure.Repository
{
    /// <summary>
    /// Database context for Identity with extended ApplicationRole
    /// </summary>
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public virtual DbSet<IdentityUserRole<string>> UserRoles { get; set; }
        public virtual DbSet<IdentityRoleClaim<string>> RoleClaims { get; set; }

        //Permissions DbSet
        public DbSet<Permission> Permissions { get; set; }

        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<UserTenantRole> UserTenantRoles { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<IdentityUserRole<string>>().ToTable("AspNetUserRoles");
            builder.Entity<IdentityRoleClaim<string>>().ToTable("AspNetRoleClaims");

            // Configure Permission entity
            builder.Entity<Permission>(entity =>
            {
                entity.Property(p => p.Id)
                    .ValueGeneratedOnAdd();

                entity.HasKey(p => p.PermissionKey);

                entity.Property(p => p.PermissionKey)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(p => p.Area)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(p => p.Action)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(p => p.Description)
                    .HasMaxLength(500);

                // Configure new properties
                entity.Property(p => p.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(p => p.UpdatedAt)
                    .IsRequired(false);

                entity.Property(p => p.IsActive)
                    .IsRequired()
                    .HasDefaultValue(true);

                // Add indexes for performance
                entity.HasIndex(p => p.IsActive)
                    .HasDatabaseName("IX_Permissions_IsActive");

                entity.HasIndex(p => p.Id)
                    .HasDatabaseName("IX_Permissions_Id");
            });

            // Configure ApplicationUser
            builder.Entity<ApplicationUser>(entity =>
            {
                entity.HasIndex(e => e.UserName)
                      .IsUnique()
                      .HasDatabaseName("IX_AspNetUsers_UserName_Unique");

                entity.HasIndex(e => e.NormalizedUserName)
                      .IsUnique()
                      .HasDatabaseName("UserNameIndex");

                entity.HasIndex(e => e.Email)
                      .IsUnique()
                      .HasDatabaseName("IX_AspNetUsers_Email_Unique");

                entity.HasIndex(e => e.NormalizedEmail)
                      .IsUnique()
                      .HasDatabaseName("EmailIndex");

                entity.Property(e => e.SystemRole)
                      .HasConversion<string>()
                      .IsRequired();
            });

            // Configure ApplicationRole
            builder.Entity<ApplicationRole>(entity =>
            {
                // Indexes for performance
                entity.HasIndex(e => e.HierarchyLevel)
                      .HasDatabaseName("IX_AspNetRoles_HierarchyLevel");

                entity.HasIndex(e => e.IsActive)
                      .HasDatabaseName("IX_AspNetRoles_IsActive");

                entity.HasIndex(e => new { e.IsActive, e.IsAssignable })
                      .HasDatabaseName("IX_AspNetRoles_IsActive_IsAssignable");

                entity.Property(e => e.IsActive)
                      .HasDefaultValue(true);
            });

            builder.Entity<ApplicationRole>(entity =>
            {
                // Unique index on HierarchyLevel
                entity.HasIndex(e => e.HierarchyLevel)
                    .IsUnique()
                    .HasDatabaseName("IX_ApplicationRole_HierarchyLevel");

                entity.Property(e => e.CreatedAt)
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(e => e.UpdatedAt)
                    .IsRequired(false);
            });

            // Configure Tenant
            builder.Entity<Tenant>(entity =>
            {
                entity.HasKey(t => t.Id);

                entity.Property(t => t.TenantType)
                    .HasConversion<string>()
                    .IsRequired();

                entity.Property(t => t.TenantName)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(t => t.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(t => t.UpdatedAt)
                    .IsRequired(false);

                entity.Property(t => t.IsActive)
                    .IsRequired()
                    .HasDefaultValue(true);

                entity.HasIndex(t => t.TenantName)
                    .HasDatabaseName("IX_Tenants_TenantName");

                entity.HasIndex(t => t.TenantType)
                    .HasDatabaseName("IX_Tenants_TenantType");

                entity.HasIndex(t => t.IsActive)
                    .HasDatabaseName("IX_Tenants_IsActive");
            });

            // Configure UserTenantRole
            builder.Entity<UserTenantRole>(entity =>
            {
                entity.HasKey(utr => utr.Id);

                // One role per user per tenant. TenantId == null represents the
                // global/cross-tenant assignment (e.g. seeded GlobalAdmin) — a user
                // can hold at most one global row AND at most one row per real tenant.
                // SQL Server treats NULLs as distinct in unique indexes, so the
                // real-tenant and global cases need separate filtered indexes.
                entity.HasIndex(utr => new { utr.UserId, utr.TenantId })
                    .IsUnique()
                    .HasFilter("[TenantId] IS NOT NULL")
                    .HasDatabaseName("IX_UserTenantRoles_UserId_TenantId");

                entity.HasIndex(utr => utr.UserId)
                    .IsUnique()
                    .HasFilter("[TenantId] IS NULL")
                    .HasDatabaseName("IX_UserTenantRoles_UserId_GlobalRole");

                entity.Property(utr => utr.AssignedAt)
                    .IsRequired()
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.HasOne(utr => utr.User)
                    .WithMany()
                    .HasForeignKey(utr => utr.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(utr => utr.Tenant)
                    .WithMany(t => t.UserTenantRoles)
                    .HasForeignKey(utr => utr.TenantId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(utr => utr.Role)
                    .WithMany()
                    .HasForeignKey(utr => utr.RoleId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(utr => utr.UserId)
                    .HasDatabaseName("IX_UserTenantRoles_UserId");

                entity.HasIndex(utr => utr.TenantId)
                    .HasDatabaseName("IX_UserTenantRoles_TenantId");
            });
        }
    }

    /// <summary>
    /// Design-time factory for EF Core migrations
    /// </summary>
    public class ApplicationDbContextDesignFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost,5330;Database=Cenium.Xtranet.IdentityService;User Id=sa;Password=YourStrong@Passw0rd123;TrustServerCertificate=True");


            return new ApplicationDbContext(optionsBuilder.Options);
        }
    }
}