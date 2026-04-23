using Microsoft.EntityFrameworkCore;
using OrderTracking.Domain.Entities;

namespace OrderTracking.Infrastructure.Persistence;

public sealed class OrderDbContext : DbContext
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options)
        : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var order = modelBuilder.Entity<Order>();
        order.ToTable("Orders");
        order.HasKey(x => x.Id);
        order.Property(x => x.Id).ValueGeneratedNever();
        order.HasIndex(x => x.Id).IsUnique();
        order.Property(x => x.Cliente).HasMaxLength(200).IsRequired();
        order.Property(x => x.Valor).HasPrecision(18, 2);
        order.Property(x => x.DataPedido).IsRequired();
        order.Property(x => x.CreatedAt).IsRequired();
        order.Property(x => x.UpdatedAt).IsRequired();
        order.Property(x => x.Status).HasConversion<int>();
    }
}
