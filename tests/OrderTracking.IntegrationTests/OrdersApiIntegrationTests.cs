using System.Net;
using System.Net.Http.Json;
using OrderTracking.Application.Dtos;
using OrderTracking.Domain.Entities;
using OrderTracking.Domain.Enums;
using OrderTracking.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace OrderTracking.IntegrationTests;

public sealed class OrdersApiIntegrationTests : IClassFixture<TestWebAppFactory>
{
    private readonly TestWebAppFactory _factory;
    private readonly HttpClient _client;

    public OrdersApiIntegrationTests(TestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Post_orders_returns_202_and_enqueues()
    {
        _factory.CapturedMessages.Clear();
        var id = Guid.NewGuid();
        var body = new CreateOrderRequest
        {
            Id = id,
            Cliente = "ACME",
            Valor = 10.5m,
            DataPedido = DateTime.UtcNow
        };
        var res = await _client.PostAsJsonAsync("/orders", body);
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Contains(_factory.CapturedMessages, m => m.Id == id);
    }

    [Fact]
    public async Task Get_orders_returns_paged_list()
    {
        var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Cliente = "Loja",
            Valor = 1,
            DataPedido = DateTime.UtcNow,
            Status = OrderStatus.Persisted,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var res = await _client.GetFromJsonAsync<PagedResult>("/orders?page=1&pageSize=10");
        Assert.NotNull(res);
        Assert.True(res!.TotalCount >= 1);
    }

    [Fact]
    public async Task Get_order_by_id_returns_404_when_missing()
    {
        var res = await _client.GetAsync($"/orders/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    private sealed class PagedResult
    {
        public int TotalCount { get; set; }
    }
}
