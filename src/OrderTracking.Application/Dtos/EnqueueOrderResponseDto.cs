namespace OrderTracking.Application.Dtos;

public sealed class EnqueueOrderResponseDto
{
    public Guid OrderId { get; init; }
    public string CorrelationId { get; init; } = null!;
    public string Message { get; init; } = null!;
}
