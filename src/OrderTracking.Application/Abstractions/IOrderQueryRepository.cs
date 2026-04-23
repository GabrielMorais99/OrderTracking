using OrderTracking.Application.Dtos;
using OrderTracking.Domain.Entities;

namespace OrderTracking.Application.Abstractions;

public interface IOrderQueryRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Order> Items, int TotalCount)> GetPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
