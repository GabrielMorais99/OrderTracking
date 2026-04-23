namespace OrderTracking.Application.Dtos;

public sealed class PagedOrdersResponse
{
    public IReadOnlyList<OrderResponseDto> Items { get; init; } = Array.Empty<OrderResponseDto>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
