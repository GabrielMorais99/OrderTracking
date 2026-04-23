using Microsoft.Extensions.Logging;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Common;
using OrderTracking.Application.Dtos;
using OrderTracking.Application.Mapping;

namespace OrderTracking.Application.Services;

public sealed class OrderQueryService : IOrderQueryService
{
    private readonly IOrderQueryRepository _repository;
    private readonly IOrderReadCache _readCache;
    private readonly ILogger<OrderQueryService> _logger;

    public OrderQueryService(
        IOrderQueryRepository repository,
        IOrderReadCache readCache,
        ILogger<OrderQueryService> logger)
    {
        _repository = repository;
        _readCache = readCache;
        _logger = logger;
    }

    public async Task<Result<OrderResponseDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var cached = await _readCache.GetAsync(id, cancellationToken);
        if (cached is not null)
        {
            _logger.LogDebug("Pedido lido do cache. OrderId={OrderId}", id);
            return Result<OrderResponseDto>.Ok(cached);
        }

        var entity = await _repository.GetByIdAsync(id, cancellationToken);
        if (entity is null)
        {
            return Result<OrderResponseDto>.Fail("NotFound", "Pedido não encontrado.");
        }

        var dto = entity.ToDto();
        await _readCache.SetAsync(dto, cancellationToken);
        return Result<OrderResponseDto>.Ok(dto);
    }

    public async Task<Result<PagedOrdersResponse>> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 100) pageSize = 20;

        var (items, total) = await _repository.GetPagedAsync(page, pageSize, cancellationToken);
        return Result<PagedOrdersResponse>.Ok(new PagedOrdersResponse
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            Items = items.Select(x => x.ToDto()).ToList()
        });
    }
}
