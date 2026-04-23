using OrderTracking.Domain.Enums;

namespace OrderTracking.Application.Dtos;

public sealed class OrderResponseDto
{
    public Guid Id { get; set; }
    public string Cliente { get; set; } = null!;
    public decimal Valor { get; set; }
    public DateTime DataPedido { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public OrderStatus Status { get; set; }
}
