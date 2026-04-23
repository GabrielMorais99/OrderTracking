namespace OrderTracking.Application.Dtos;

public sealed class CreateOrderRequest
{
    public Guid Id { get; set; }
    public string Cliente { get; set; } = null!;
    public decimal Valor { get; set; }
    public DateTime DataPedido { get; set; }
}
