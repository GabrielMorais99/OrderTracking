using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using OrderTracking.Infrastructure.Options;
using RabbitMQ.Client;

namespace OrderTracking.Infrastructure.Health;

public sealed class RabbitMqHealthCheck : IHealthCheck
{
    private readonly IOptionsMonitor<RabbitMqOptions> _options;

    public RabbitMqHealthCheck(IOptionsMonitor<RabbitMqOptions> options)
    {
        _options = options;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var o = _options.CurrentValue;
            var factory = new ConnectionFactory
            {
                HostName = o.Host,
                Port = o.Port,
                UserName = o.User,
                Password = o.Password,
                VirtualHost = o.VirtualHost
            };
            await using var conn = await factory.CreateConnectionAsync(cancellationToken);
            return HealthCheckResult.Healthy("RabbitMQ acessível.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Falha no RabbitMQ.", ex);
        }
    }
}
