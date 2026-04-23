using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderTracking.Infrastructure.Persistence;

public sealed class OrderDbContextFactory : IDesignTimeDbContextFactory<OrderDbContext>
{
    public OrderDbContext CreateDbContext(string[] args)
    {
        var o = new DbContextOptionsBuilder<OrderDbContext>();
        o.UseSqlServer("Server=localhost,1433;Database=OrderTracking;User Id=sa;Password=Your_password123!;TrustServerCertificate=True");
        return new OrderDbContext(o.Options);
    }
}
