using Identity2.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Identity2.Infrastructure.Repository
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
                .UseSqlServer("Server=.; Database=Cenium.Commerce.Identity2;Integrated Security=True");

            return new ApplicationDbContext(optionsBuilder.Options);
        }
    }
}