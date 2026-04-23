using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Dtos;

namespace OrderTracking.Infrastructure.Caching;

public sealed class NoOpOrderReadCache : IOrderReadCache
{
    public Task<OrderResponseDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<OrderResponseDto?>(null);

    public Task SetAsync(OrderResponseDto order, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
