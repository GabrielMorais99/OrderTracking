using OrderTracking.Application.Dtos;
using OrderTracking.Application.Validators;

namespace OrderTracking.UnitTests;

public class CreateOrderRequestValidatorTests
{
    private readonly CreateOrderRequestValidator _validator = new();

    [Fact]
    public void Fails_when_id_empty()
    {
        var r = _validator.Validate(new CreateOrderRequest
        {
            Id = default,
            Cliente = "AB",
            Valor = 1,
            DataPedido = DateTime.UtcNow
        });
        Assert.False(r.IsValid);
    }

    [Fact]
    public void Fails_when_valor_not_positive()
    {
        var r = _validator.Validate(new CreateOrderRequest
        {
            Id = Guid.NewGuid(),
            Cliente = "AB",
            Valor = 0,
            DataPedido = DateTime.UtcNow
        });
        Assert.False(r.IsValid);
    }

    [Fact]
    public void Fails_when_cliente_too_short()
    {
        var r = _validator.Validate(new CreateOrderRequest
        {
            Id = Guid.NewGuid(),
            Cliente = "A",
            Valor = 1,
            DataPedido = DateTime.UtcNow
        });
        Assert.False(r.IsValid);
    }
}
