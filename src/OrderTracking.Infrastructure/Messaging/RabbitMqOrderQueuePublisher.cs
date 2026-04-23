using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Messaging;
using OrderTracking.Infrastructure.Options;
using RabbitMQ.Client;

namespace OrderTracking.Infrastructure.Messaging;

public sealed class RabbitMqOrderQueuePublisher : IOrderQueuePublisher, IAsyncDisposable, IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConnectionFactory _factory;
    private readonly string _queueName;
    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqOrderQueuePublisher(IOptions<RabbitMqOptions> options)
    {
        var o = options.Value;
        _queueName = o.QueueName;
        _factory = new ConnectionFactory
        {
            HostName = o.Host,
            Port = o.Port,
            UserName = o.User,
            Password = o.Password,
            VirtualHost = o.VirtualHost
        };
    }

    public async Task PublishAsync(OrderQueueMessage message, CancellationToken cancellationToken = default)
    {
        var connection = await EnsureConnectionAsync(cancellationToken);
        _channel ??= await connection.CreateChannelAsync();
        await _channel!.QueueDeclareAsync(
            _queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(message, Json);
        await _channel!.BasicPublishAsync(
            string.Empty,
            _queueName,
            new ReadOnlyMemory<byte>(body),
            cancellationToken);
    }

    private async Task<IConnection> EnsureConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not null)
            {
                return _connection;
            }

            _connection = await _factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _channel?.Dispose();
        if (_connection is not null) _ = _connection.CloseAsync();
        _connection?.Dispose();
        _gate.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync();
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync();
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }
}
