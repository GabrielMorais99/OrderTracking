using OrderTracking.Application.Dtos;

namespace OrderTracking.Application.Abstractions;

public interface IOrderReadCache
{
    Task<OrderResponseDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task SetAsync(OrderResponseDto order, CancellationToken cancellationToken = default);
    Task RemoveAsync(Guid id, CancellationToken cancellationToken = default);
}
