using OrderTracking.Application.Dtos;
using OrderTracking.Application.Common;

namespace OrderTracking.Application.Services;

public interface IOrderCommandService
{
    Task<Result<EnqueueOrderResponseDto>> EnqueueNewOrderAsync(
        CreateOrderRequest request,
        string? incomingCorrelationId,
        CancellationToken cancellationToken = default);
}
