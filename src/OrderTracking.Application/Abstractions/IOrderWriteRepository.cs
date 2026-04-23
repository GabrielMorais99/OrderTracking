using OrderTracking.Domain.Entities;

namespace OrderTracking.Application.Abstractions;

public interface IOrderWriteRepository
{
    Task<bool> ExistsByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Order order, CancellationToken cancellationToken = default);
}
