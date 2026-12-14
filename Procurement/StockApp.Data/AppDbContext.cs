using Microsoft.EntityFrameworkCore;
using StockApp.Data.Entities;
using System.Reflection.Emit;

namespace StockApp.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<LoginLog> LoginLogs => Set<LoginLog>();
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<UserAuth> UserAuths => Set<UserAuth>();
        public DbSet<Warehouse> Warehouses => Set<Warehouse>();

        public DbSet<AppParameter> AppParameters => Set<AppParameter>();
        public DbSet<AppParameterValue> AppParameterValues => Set<AppParameterValue>();

        public DbSet<Supplier> Suppliers => Set<Supplier>();

        public DbSet<Category> Categories => Set<Category>();

        public DbSet<Item> Items => Set<Item>();

        public DbSet<Role> Roles => Set<Role>();

        public DbSet<Menu> Menus => Set<Menu>();

        public DbSet<RoleUser> RoleUsers => Set<RoleUser>();

        public DbSet<RoleMenu> RoleMenus => Set<RoleMenu>();

        public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

        public DbSet<ErrorLog> ErrorLogs => Set<ErrorLog>();

        public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

        public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

        public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
        public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<PasswordResetToken>(e =>
            {
                e.ToTable("PasswordResetTokens");
                e.HasKey(x => x.Id);
                e.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
                e.Property(x => x.IpAddress).HasMaxLength(64);
                e.HasIndex(x => x.TokenHash).IsUnique();
                e.HasOne(x => x.UserAuth).WithMany().HasForeignKey(x => x.UserAuthId).OnDelete(DeleteBehavior.Cascade);
            });

            #region purchase order
            builder.Entity<PurchaseOrder>(e =>
            {
                e.ToTable("PurchaseOrders");
                e.HasKey(x => x.Id);
                e.Property(x => x.PoNumber).HasMaxLength(30).IsRequired();
                e.Property(x => x.OrderDate).HasColumnType("date");
                e.Property(x => x.ExpectedDate).HasColumnType("date");
                e.Property(x => x.OrderType).HasMaxLength(10).IsRequired();
                e.Property(x => x.VatPercent).HasColumnType("decimal(5,2)");
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.Notes).HasMaxLength(500);
                e.Property(x => x.ApprovedBy).HasMaxLength(450);
                e.Property(x => x.CreatedBy).HasMaxLength(450);
                e.Property(x => x.UpdatedBy).HasMaxLength(450);
                e.HasIndex(x => x.PoNumber).IsUnique();
                e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(x => x.Lines).WithOne(x => x.PurchaseOrder).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<PurchaseOrderLine>(e =>
            {
                e.ToTable("PurchaseOrderLines");
                e.HasKey(x => x.Id);
                e.Property(x => x.Description).HasMaxLength(300);
                e.Property(x => x.Quantity).HasColumnType("decimal(18,2)");
                e.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
            });
            #endregion

            #region auth

            builder.Entity<UserAuth>(e =>
            {
                e.ToTable("UserAuth");
                e.Property(x => x.UserName).HasMaxLength(100);
                e.Property(x => x.PasswordHash).HasMaxLength(500);
                e.HasIndex(x => x.UserName).IsUnique();
                e.HasIndex(x => x.EmployeeId).IsUnique();   // 1 karyawan = 1 akun
                e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region admin

            builder.Entity<RoleMenu>(e =>
            {
                e.ToTable("RoleMenus");
                e.HasKey(x => new { x.RoleId, x.MenuId });
                e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Menu).WithMany().HasForeignKey(x => x.MenuId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<LoginLog>(e =>
            {
                e.Property(x => x.UserName).HasMaxLength(256);
                e.Property(x => x.FailReason).HasMaxLength(100);
                e.Property(x => x.IpAddress).HasMaxLength(64);
                e.Property(x => x.UserAgent).HasMaxLength(512);
                e.HasIndex(x => x.CreatedAt);
            });

            builder.Entity<Role>(e =>
            {
                e.ToTable("Roles");
                e.Property(x => x.Name).HasMaxLength(50).IsRequired();
                e.Property(x => x.Description).HasMaxLength(300);
                e.HasIndex(x => x.Name).IsUnique();
            });

            builder.Entity<Menu>(e =>
            {
                e.ToTable("Menus");
                e.Property(x => x.Path).HasMaxLength(100).IsRequired();
                e.Property(x => x.Title).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(300);
                e.Property(x => x.Icon).HasMaxLength(30);
                e.Property(x => x.GroupName).HasMaxLength(50).IsRequired();
                e.HasIndex(x => x.Path).IsUnique();
            });

            builder.Entity<EmailLog>(e =>
            {
                e.ToTable("EmailLogs");
                e.HasKey(x => x.Id);
                e.Property(x => x.ToAddress).HasMaxLength(256).IsRequired();
                e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
                e.Property(x => x.Purpose).HasMaxLength(50).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.ErrorMessage).HasMaxLength(1000);
            });

            #endregion

            #region master data

            builder.Entity<Employee>(e =>
            {
                e.Property(x => x.Nik).HasMaxLength(30);
                e.Property(x => x.Name).HasMaxLength(150);
                e.Property(x => x.Email).HasMaxLength(150);
                e.Property(x => x.Position).HasMaxLength(100);
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => x.Nik).IsUnique();
            });

            builder.Entity<AppParameter>(e =>
            {
                e.Property(x => x.Code).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.Name).HasMaxLength(150);
                e.Property(x => x.Description).HasMaxLength(300);
                e.Property(x => x.UpdatedBy).HasMaxLength(100);
                e.HasIndex(x => x.Code).IsUnique();
            });

            builder.Entity<AppParameterValue>(e =>
            {
                e.Property(x => x.Code).HasMaxLength(20).IsUnicode(false);
                e.Property(x => x.Value).HasMaxLength(500);
                e.Property(x => x.Label).HasMaxLength(150);
                e.Property(x => x.UpdatedBy).HasMaxLength(100);
                e.HasOne(x => x.Parameter).WithMany(x => x.Values).HasForeignKey(x => x.ParameterId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Item>(e =>
            {
                e.Property(x => x.Code).HasMaxLength(30);
                e.Property(x => x.Name).HasMaxLength(200);
                e.Property(x => x.Unit).HasMaxLength(20);
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.MinStock).HasPrecision(18, 2);
                e.Property(x => x.ImageContentType).HasMaxLength(50).IsUnicode(false);
                e.Property(x => x.ImageFileName).HasMaxLength(200);
                e.HasIndex(x => x.Code).IsUnique();
                e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region audit trail
            builder.Entity<ErrorLog>(e =>
            {
                e.ToTable("ErrorLogs");
                e.HasKey(x => x.Id);
                e.Property(x => x.Source).HasMaxLength(20).IsRequired();
                e.Property(x => x.Level).HasMaxLength(20).IsRequired();
                e.Property(x => x.Message).HasMaxLength(1000).IsRequired();
                e.Property(x => x.ExceptionType).HasMaxLength(200);
                e.Property(x => x.RequestPath).HasMaxLength(300);
                e.Property(x => x.HttpMethod).HasMaxLength(10);
                e.Property(x => x.UserId).HasMaxLength(450);
                e.Property(x => x.TraceId).HasMaxLength(64);
            });


            builder.Entity<ActivityLog>(e =>
            {
                e.ToTable("ActivityLogs");
                e.HasKey(x => x.Id);
                e.Property(x => x.UserId).HasMaxLength(450);
                e.Property(x => x.UserName).HasMaxLength(256).IsRequired();
                e.Property(x => x.Action).HasMaxLength(20).IsRequired();
                e.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
                e.Property(x => x.EntityId).HasMaxLength(50).IsRequired();
                e.Property(x => x.Summary).HasMaxLength(300);
                e.Property(x => x.IpAddress).HasMaxLength(64);
            });


            #endregion
        }

        // Mengisi CreatedAt / UpdatedAt otomatis untuk semua data master.
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            {
                if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
                if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
            }
            return base.SaveChangesAsync(cancellationToken);
        }
    }
}