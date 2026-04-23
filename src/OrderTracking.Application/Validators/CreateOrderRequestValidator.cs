using FluentValidation;
using OrderTracking.Application.Dtos;

namespace OrderTracking.Application.Validators;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public const int MinClienteLength = 2;

    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("O Id do pedido é obrigatório.");

        RuleFor(x => x.Cliente)
            .NotEmpty()
            .WithMessage("O cliente é obrigatório.")
            .MinimumLength(MinClienteLength)
            .WithMessage($"O nome do cliente deve ter no mínimo {MinClienteLength} caracteres.");

        RuleFor(x => x.Valor)
            .GreaterThan(0)
            .WithMessage("O valor deve ser maior que zero.");

        RuleFor(x => x.DataPedido)
            .NotEmpty()
            .Must(d => d != default)
            .WithMessage("A data do pedido é obrigatória.")
            .LessThanOrEqualTo(_ => DateTime.UtcNow.AddDays(1))
            .WithMessage("A data do pedido não é válida.");
    }
}
