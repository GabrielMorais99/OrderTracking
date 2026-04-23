using FluentValidation;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Common;
using OrderTracking.Application.Dtos;
using OrderTracking.Application.Messaging;
using OrderTracking.Application.Validators;

namespace OrderTracking.Application.Services;

public sealed class OrderCommandService : IOrderCommandService
{
    private readonly IValidator<CreateOrderRequest> _createValidator;
    private readonly IOrderQueuePublisher _publisher;
    private readonly ILogger<OrderCommandService> _logger;

    public OrderCommandService(
        IValidator<CreateOrderRequest> createValidator,
        IOrderQueuePublisher publisher,
        ILogger<OrderCommandService> logger)
    {
        _createValidator = createValidator;
        _publisher = publisher;
        _logger = logger;
    }

    public async Task<Result<EnqueueOrderResponseDto>> EnqueueNewOrderAsync(
        CreateOrderRequest request,
        string? incomingCorrelationId,
        CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var msg = string.Join("; ", validation.Errors.Select(e => e.ErrorMessage));
            return Result<EnqueueOrderResponseDto>.Fail("Validation", msg);
        }

        var correlationId = string.IsNullOrWhiteSpace(incomingCorrelationId)
            ? Guid.NewGuid().ToString("D")
            : incomingCorrelationId.Trim();

        _logger.LogInformation(
            "Enfileirando pedido. OrderId={OrderId} CorrelationId={CorrelationId} Cliente={Cliente} Valor={Valor} DataPedido={DataPedido:O}",
            request.Id,
            correlationId,
            request.Cliente,
            request.Valor,
            request.DataPedido);

        var message = new OrderQueueMessage
        {
            Id = request.Id,
            Cliente = request.Cliente,
            Valor = request.Valor,
            DataPedido = request.DataPedido,
            CorrelationId = correlationId
        };

        await _publisher.PublishAsync(message, cancellationToken);

        return Result<EnqueueOrderResponseDto>.Ok(new EnqueueOrderResponseDto
        {
            OrderId = request.Id,
            CorrelationId = correlationId,
            Message = "Pedido recebido e enviado para processamento assíncrono."
        });
    }
}
