using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Messaging;
using OrderTracking.Infrastructure.Persistence;

namespace OrderTracking.IntegrationTests;

public sealed class TestWebAppFactory : WebApplicationFactory<Program>
{
    public readonly List<OrderQueueMessage> CapturedMessages = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Test:InMemory", "true");
        builder.ConfigureServices(services =>
        {
            foreach (var d in services.Where(d => d.ServiceType == typeof(IOrderQueuePublisher)).ToList()) services.Remove(d);
            services.AddSingleton<IOrderQueuePublisher>(_ => new FakeOrderQueuePublisher(this));
        });
    }
}

internal sealed class FakeOrderQueuePublisher : IOrderQueuePublisher
{
    private readonly TestWebAppFactory _factory;

    public FakeOrderQueuePublisher(TestWebAppFactory factory)
    {
        _factory = factory;
    }

    public Task PublishAsync(OrderQueueMessage message, CancellationToken cancellationToken = default)
    {
        _factory.CapturedMessages.Add(message);
        return Task.CompletedTask;
    }
}
