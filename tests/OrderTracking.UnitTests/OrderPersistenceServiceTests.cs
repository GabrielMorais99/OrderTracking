using Moq;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Messaging;
using OrderTracking.Application.Persistence;
using OrderTracking.Application.Services;
using OrderTracking.Application.Validators;
using OrderTracking.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace OrderTracking.UnitTests;

public class OrderPersistenceServiceTests
{
    [Fact]
    public async Task Returns_duplicate_when_order_exists()
    {
        var write = new Mock<IOrderWriteRepository>();
        write.Setup(x => x.ExistsByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var cache = new Mock<IOrderReadCache>();
        var validator = new OrderQueueMessageValidator();
        var sut = new OrderPersistenceService(
            write.Object,
            cache.Object,
            validator,
            NullLogger<OrderPersistenceService>.Instance);

        var m = new OrderQueueMessage
        {
            Id = Guid.NewGuid(),
            Cliente = "AB",
            Valor = 1,
            DataPedido = DateTime.UtcNow,
            CorrelationId = "c1"
        };
        var r = await sut.TryPersistFromQueueMessageAsync(m);
        Assert.Equal(PersistOrderOutcome.Duplicate, r);
        write.Verify(x => x.AddAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
