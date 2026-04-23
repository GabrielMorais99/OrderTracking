using OrderTracking.Application.Dtos;
using OrderTracking.Application.Common;

namespace OrderTracking.Application.Services;

public interface IOrderQueryService
{
    Task<Result<OrderResponseDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<PagedOrdersResponse>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
