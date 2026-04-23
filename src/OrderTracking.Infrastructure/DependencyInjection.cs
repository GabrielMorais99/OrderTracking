using HealthChecks.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrderTracking.Application.Abstractions;
using OrderTracking.Infrastructure.Caching;
using OrderTracking.Infrastructure.Health;
using OrderTracking.Infrastructure.Messaging;
using OrderTracking.Infrastructure.Options;
using OrderTracking.Infrastructure.Persistence;

namespace OrderTracking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        if (configuration.GetValue("Test:InMemory", false))
        {
            services.AddDbContext<OrderDbContext>(o => o.UseInMemoryDatabase("order-tracking-tests"));
        }
        else
        {
            var cs = configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Connection string 'Default' is required.");
            services.AddDbContext<OrderDbContext>(o => o.UseSqlServer(cs, b =>
            {
                b.MigrationsAssembly(typeof(OrderDbContext).Assembly.FullName);
            }));
        }

        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<IOrderQueuePublisher, RabbitMqOrderQueuePublisher>();

        services.AddScoped<IOrderQueryRepository, OrderRepository>();
        services.AddScoped<IOrderWriteRepository, OrderRepository>();
        services.AddSingleton<RabbitMqHealthCheck>();

        var mongo = configuration.GetSection(MongoOptions.SectionName).Get<MongoOptions>();
        if (!string.IsNullOrWhiteSpace(mongo?.ConnectionString) && !string.IsNullOrWhiteSpace(mongo?.Database))
        {
            services.Configure<MongoOptions>(configuration.GetSection(MongoOptions.SectionName));
            services.AddSingleton<IOrderReadCache, MongoOrderReadCache>();
        }
        else
        {
            services.AddSingleton<IOrderReadCache, NoOpOrderReadCache>();
        }

        return services;
    }

    public static IHealthChecksBuilder AddAppHealthChecks(
        this IHealthChecksBuilder healthChecks,
        IConfiguration configuration)
    {
        if (!configuration.GetValue("Test:InMemory", false))
        {
            var cs = configuration.GetConnectionString("Default");
            if (!string.IsNullOrEmpty(cs))
            {
                healthChecks.AddSqlServer(cs, name: "sql");
            }
        }

        if (!configuration.GetValue("Test:InMemory", false))
        {
            healthChecks.AddCheck<RabbitMqHealthCheck>("rabbit");
        }

        return healthChecks;
    }
}
