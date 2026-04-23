using FluentValidation;
using OrderTracking.Application.Messaging;

namespace OrderTracking.Application.Validators;

public sealed class OrderQueueMessageValidator : AbstractValidator<OrderQueueMessage>
{
    public const int MinClienteLength = 2;

    public OrderQueueMessageValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Cliente)
            .NotEmpty()
            .MinimumLength(MinClienteLength);
        RuleFor(x => x.Valor).GreaterThan(0);
        RuleFor(x => x.DataPedido)
            .NotEmpty()
            .Must(d => d != default)
            .LessThanOrEqualTo(_ => DateTime.UtcNow.AddDays(1));
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}
