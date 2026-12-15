using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;

namespace OrderManagement.Infrastructure.Persistence;

public class AppDbContext : DbContext, IUnitOfWork
{
    private IDbContextTransaction? _transaction;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Product>(e =>
        {
            e.ToTable("Products");
            e.Property(p => p.Sku).IsRequired().HasMaxLength(40);
            e.Property(p => p.Name).IsRequired().HasMaxLength(200);
            e.Property(p => p.Description).HasMaxLength(1000);
            e.Property(p => p.Price).HasColumnType("decimal(18,2)");
            // SQL Server generates rowversion itself; SQLite has no equivalent, so the
            // concurrency token is only configured where the database can maintain it.
            if (Database.IsSqlServer())
                e.Property(p => p.RowVersion).IsRowVersion();
            else
                e.Ignore(p => p.RowVersion);
            e.HasIndex(p => p.Sku).IsUnique();
        });

        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.Property(c => c.FullName).IsRequired().HasMaxLength(150);
            e.Property(c => c.Email).IsRequired().HasMaxLength(256);
            e.Property(c => c.PhoneNumber).HasMaxLength(30);
            e.Property(c => c.ShippingAddress).HasMaxLength(500);
            e.HasIndex(c => c.Email).IsUnique();
        });

        b.Entity<CartItem>(e =>
        {
            e.ToTable("CartItems");
            e.HasOne(c => c.Customer).WithMany(c => c.CartItems).HasForeignKey(c => c.CustomerId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Product).WithMany().HasForeignKey(c => c.ProductId)
             .OnDelete(DeleteBehavior.Restrict);
            // One row per product per customer: quantities are merged, never duplicated.
            e.HasIndex(c => new { c.CustomerId, c.ProductId }).IsUnique();
        });

        b.Entity<Order>(e =>
        {
            e.ToTable("Orders");
            e.Property(o => o.OrderNumber).IsRequired().HasMaxLength(40);
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.ShippingAddress).HasMaxLength(500);
            e.Ignore(o => o.TotalAmount);
            e.HasIndex(o => o.OrderNumber).IsUnique();
            e.HasIndex(o => new { o.CustomerId, o.PlacedAtUtc });
            e.HasOne(o => o.Customer).WithMany(c => c.Orders).HasForeignKey(o => o.CustomerId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems");
            e.Property(i => i.ProductName).IsRequired().HasMaxLength(200);
            e.Property(i => i.UnitPrice).HasColumnType("decimal(18,2)");
            e.Ignore(i => i.LineTotal);
            e.HasOne(i => i.Order).WithMany(o => o.Items).HasForeignKey(i => i.OrderId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAtUtc = DateTime.UtcNow;
            else if (entry.State == EntityState.Modified) entry.Entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        return base.SaveChangesAsync(ct);
    }

    public async Task<IAsyncDisposable> BeginTransactionAsync(CancellationToken ct = default)
    {
        _transaction = await Database.BeginTransactionAsync(ct);
        return _transaction;
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }
}
