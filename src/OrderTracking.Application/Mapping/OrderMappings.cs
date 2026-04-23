using OrderTracking.Application.Dtos;
using OrderTracking.Domain.Entities;

namespace OrderTracking.Application.Mapping;

public static class OrderMappings
{
    public static OrderResponseDto ToDto(this Order order) => new()
    {
        Id = order.Id,
        Cliente = order.Cliente,
        Valor = order.Valor,
        DataPedido = order.DataPedido,
        CreatedAt = order.CreatedAt,
        UpdatedAt = order.UpdatedAt,
        Status = order.Status
    };
}
