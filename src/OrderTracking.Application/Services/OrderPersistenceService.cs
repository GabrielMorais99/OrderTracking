using FluentValidation;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Messaging;
using OrderTracking.Application.Persistence;
using OrderTracking.Application.Validators;
using OrderTracking.Domain.Entities;
using OrderTracking.Domain.Enums;

namespace OrderTracking.Application.Services;

public sealed class OrderPersistenceService : IOrderPersistenceService
{
    private readonly IOrderWriteRepository _write;
    private readonly IOrderReadCache _cache;
    private readonly IValidator<OrderQueueMessage> _messageValidator;
    private readonly ILogger<OrderPersistenceService> _logger;

    public OrderPersistenceService(
        IOrderWriteRepository write,
        IOrderReadCache cache,
        IValidator<OrderQueueMessage> messageValidator,
        ILogger<OrderPersistenceService> logger)
    {
        _write = write;
        _cache = cache;
        _messageValidator = messageValidator;
        _logger = logger;
    }

    public async Task<PersistOrderOutcome> TryPersistFromQueueMessageAsync(
        OrderQueueMessage message,
        CancellationToken cancellationToken = default)
    {
        var v = await _messageValidator.ValidateAsync(message, cancellationToken);
        if (!v.IsValid)
        {
            _logger.LogWarning(
                "Mensagem inválida após deserialização. CorrelationId={CorrelationId} Erros={Erros}",
                message.CorrelationId,
                string.Join("; ", v.Errors.Select(e => e.ErrorMessage)));
            return PersistOrderOutcome.Invalid;
        }

        if (await _write.ExistsByIdAsync(message.Id, cancellationToken))
        {
            _logger.LogInformation(
                "Idempotência: pedido já existente, ignorando. OrderId={OrderId} CorrelationId={CorrelationId}",
                message.Id,
                message.CorrelationId);
            return PersistOrderOutcome.Duplicate;
        }

        var now = DateTime.UtcNow;
        var order = new Order
        {
            Id = message.Id,
            Cliente = message.Cliente,
            Valor = message.Valor,
            DataPedido = message.DataPedido,
            Status = OrderStatus.Persisted,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _write.AddAsync(order, cancellationToken);
        _logger.LogInformation(
            "Pedido persistido. OrderId={OrderId} CorrelationId={CorrelationId}",
            order.Id,
            message.CorrelationId);

        await _cache.RemoveAsync(order.Id, cancellationToken);
        return PersistOrderOutcome.Created;
    }
}
