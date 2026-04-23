using OrderTracking.Application.Messaging;

namespace OrderTracking.Application.Abstractions;

public interface IOrderQueuePublisher
{
    Task PublishAsync(OrderQueueMessage message, CancellationToken cancellationToken = default);
}
