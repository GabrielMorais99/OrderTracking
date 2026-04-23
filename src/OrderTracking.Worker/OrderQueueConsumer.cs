using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Messaging;
using OrderTracking.Application.Persistence;
using OrderTracking.Infrastructure.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using IChannel = RabbitMQ.Client.IChannel;
using IConnection = RabbitMQ.Client.IConnection;

namespace OrderTracking.Worker;

public sealed class OrderQueueConsumer : BackgroundService
{
    // Registrado no AddSource("OrderTracking.Worker") do Program.cs.
    // Cria um span por mensagem consumida, visivel no Jaeger.
    private static readonly ActivitySource Activity = new("OrderTracking.Worker");

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderQueueConsumer> _logger;
    private readonly IOptionsMonitor<RabbitMqOptions> _rabbit;

    public OrderQueueConsumer(
        IServiceScopeFactory scopeFactory,
        ILogger<OrderQueueConsumer> logger,
        IOptionsMonitor<RabbitMqOptions> rabbit)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _rabbit = rabbit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = _rabbit.CurrentValue;
        var factory = new ConnectionFactory
        {
            HostName = o.Host,
            Port = o.Port,
            UserName = o.User,
            Password = o.Password,
            VirtualHost = o.VirtualHost
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;
            try
            {
                _logger.LogInformation("Conectando ao RabbitMQ em {Host}:{Port} fila {Queue}", o.Host, o.Port, o.QueueName);
                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync();
                await channel.QueueDeclareAsync(
                    o.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (sender, e) => HandleAsync(e, channel, stoppingToken);

                var tag = await channel.BasicConsumeAsync(
                    o.QueueName,
                    false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("Consumer registrado. Tag={Tag}", tag);
                try
                {
                    await Task.Delay(Timeout.Infinite, stoppingToken);
                }
                catch (TaskCanceledException)
                {
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falha no consumidor. Nova tentativa em 5s.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            finally
            {
                if (channel is not null) await channel.CloseAsync();
                connection?.Dispose();
            }
        }
    }

    private async Task HandleAsync(BasicDeliverEventArgs e, IChannel ch, CancellationToken stoppingToken)
    {
        int attempts = 0;
        if (e.BasicProperties?.Headers is not null &&
            e.BasicProperties.Headers.TryGetValue("x-retry", out var h) && h is int i1)
        {
            attempts = i1;
        }
        else if (e.BasicProperties?.Headers is not null &&
                 e.BasicProperties.Headers.TryGetValue("x-retry", out var h2) && h2 is long i2)
        {
            attempts = (int)i2;
        }

        using var activity = Activity.StartActivity("order.consume", ActivityKind.Consumer);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.destination", e.RoutingKey);
        activity?.SetTag("messaging.message_payload_size_bytes", e.Body.Length);

        try
        {
            var text = Encoding.UTF8.GetString(e.Body.Span);
            _logger.LogDebug("Mensagem recebida. DeliveryTag={Tag} Tamanho={Size}", e.DeliveryTag, e.Body.Length);

            OrderQueueMessage? message = JsonSerializer.Deserialize<OrderQueueMessage>(text, Json);
            if (message is null)
            {
                _logger.LogWarning("Deserialização nula, ack para descartar.");
                activity?.SetTag("order.outcome", "null");
                await ch.BasicAckAsync(e.DeliveryTag, false, stoppingToken);
                return;
            }

            activity?.SetTag("order.id", message.Id.ToString());
            activity?.SetTag("order.correlation_id", message.CorrelationId);

            await using var scope = _scopeFactory.CreateAsyncScope();
            var persistence = scope.ServiceProvider.GetRequiredService<IOrderPersistenceService>();
            var outcome = await persistence.TryPersistFromQueueMessageAsync(message, stoppingToken);

            activity?.SetTag("order.outcome", outcome.ToString());

            switch (outcome)
            {
                case PersistOrderOutcome.Created:
                case PersistOrderOutcome.Duplicate:
                case PersistOrderOutcome.Invalid:
                    await ch.BasicAckAsync(e.DeliveryTag, false, stoppingToken);
                    break;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            if (attempts >= 3)
            {
                _logger.LogError(ex, "Máximo de retentativas. Ack para evitar loop infinito. DeliveryTag={Tag}", e.DeliveryTag);
                await ch.BasicAckAsync(e.DeliveryTag, false, stoppingToken);
                return;
            }

            _logger.LogWarning(ex, "Erro no processamento. Nack requeue. Tentativa {Attempt} DeliveryTag={Tag}", attempts + 1, e.DeliveryTag);
            await ch.BasicNackAsync(e.DeliveryTag, false, requeue: true, stoppingToken);
        }
    }
}
