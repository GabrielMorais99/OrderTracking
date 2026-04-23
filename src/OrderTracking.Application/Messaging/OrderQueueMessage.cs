namespace OrderTracking.Application.Messaging;

public sealed class OrderQueueMessage
{
    public Guid Id { get; set; }
    public string Cliente { get; set; } = null!;
    public decimal Valor { get; set; }
    public DateTime DataPedido { get; set; }
    public string CorrelationId { get; set; } = null!;
}
