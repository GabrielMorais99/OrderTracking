using OrderTracking.Application.Messaging;
using OrderTracking.Application.Persistence;

namespace OrderTracking.Application.Abstractions;

public interface IOrderPersistenceService
{
    Task<PersistOrderOutcome> TryPersistFromQueueMessageAsync(
        OrderQueueMessage message,
        CancellationToken cancellationToken = default);
}
