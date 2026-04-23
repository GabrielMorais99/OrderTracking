using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Dtos;
using OrderTracking.Domain.Enums;
using OrderTracking.Infrastructure.Options;

namespace OrderTracking.Infrastructure.Caching;

public sealed class MongoOrderReadCache : IOrderReadCache
{
    private readonly IMongoCollection<OrderCacheDocument> _col;
    private readonly ILogger<MongoOrderReadCache> _logger;

    public MongoOrderReadCache(
        IOptions<MongoOptions> options,
        ILogger<MongoOrderReadCache> logger)
    {
        _logger = logger;
        var o = options.Value;
        var client = new MongoClient(o.ConnectionString);
        var database = client.GetDatabase(o.Database);
        _col = database.GetCollection<OrderCacheDocument>(o.OrdersCollection);
    }

    public async Task<OrderResponseDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var f = await _col.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (f is null) return null;
        return new OrderResponseDto
        {
            Id = f.Id,
            Cliente = f.Cliente,
            Valor = f.Valor,
            DataPedido = f.DataPedido,
            CreatedAt = f.CreatedAt,
            UpdatedAt = f.UpdatedAt,
            Status = f.Status
        };
    }

    public async Task SetAsync(OrderResponseDto order, CancellationToken cancellationToken = default)
    {
        var doc = new OrderCacheDocument
        {
            Id = order.Id,
            Cliente = order.Cliente,
            Valor = order.Valor,
            DataPedido = order.DataPedido,
            CreatedAt = order.CreatedAt,
            UpdatedAt = order.UpdatedAt,
            Status = order.Status
        };
        var opts = new ReplaceOptions { IsUpsert = true };
        await _col.ReplaceOneAsync(
            x => x.Id == order.Id,
            doc,
            opts,
            cancellationToken);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _col.DeleteOneAsync(x => x.Id == id, cancellationToken);
    }

    [BsonIgnoreExtraElements]
    private sealed class OrderCacheDocument
    {
        [BsonId]
        [BsonRepresentation(BsonType.String)]
        public Guid Id { get; set; }
        public string Cliente { get; set; } = null!;
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Valor { get; set; }
        public DateTime DataPedido { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public OrderStatus Status { get; set; }
    }
}
