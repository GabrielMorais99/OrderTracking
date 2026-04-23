// =============================================================================
// OrdersController — Endpoints HTTP de pedidos (camada de apresentação).
// -----------------------------------------------------------------------------
// Este controller é propositalmente "fino": ele só traduz HTTP <-> serviços
// de aplicação. Toda a regra (validação, enfileiramento, idempotência) vive
// em IOrderCommandService / IOrderQueryService. Importante: o POST NÃO grava
// pedido novo no SQL — apenas publica na fila (RabbitMQ). Quem persiste é o
// Worker. Os GETs leem direto do SQL (com cache opcional).
// =============================================================================

using Microsoft.AspNetCore.Mvc;
using OrderTracking.Api.Middleware;
using OrderTracking.Application.Common;
using OrderTracking.Application.Dtos;
using OrderTracking.Application.Services;

namespace OrderTracking.Api.Controllers;

[ApiController]
[Route("orders")]
[Tags("Pedidos")]
[Produces("application/json")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderCommandService _commands;
    private readonly IOrderQueryService _query;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(
        IOrderCommandService commands,
        IOrderQueryService query,
        ILogger<OrdersController> logger)
    {
        _commands = commands;
        _query = query;
        _logger = logger;
    }

    /// <summary>Enfileira um novo pedido para processamento assíncrono.</summary>
    /// <remarks>
    /// A API valida o payload e publica uma mensagem na fila do RabbitMQ.
    /// O Worker consome essa fila, valida novamente, trata idempotência pelo
    /// Id e só então grava no SQL. Por isso o retorno é 202 (Accepted).
    /// </remarks>
    [HttpPost]
    [EndpointSummary("Enfileirar novo pedido")]
    [EndpointDescription("Valida e publica o pedido na fila; não grava no SQL.")]
    [ProducesResponseType(typeof(EnqueueOrderResponseDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var incoming = HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string;

        var result = await _commands.EnqueueNewOrderAsync(request, incoming, cancellationToken);

        if (!result.IsSuccess)
        {
            return BadRequest(
                new
                {
                    error = result.ErrorCode,
                    message = result.ErrorMessage
                });
        }

        return Accepted(
            $"/orders/{result.Value!.OrderId}",
            result.Value);
    }

    /// <summary>Obtém os detalhes de um pedido já processado.</summary>
    /// <remarks>
    /// Só retorna 200 depois que o Worker persistiu o pedido no SQL. Antes
    /// disso o recurso não existe (fluxo assíncrono é esse de propósito).
    /// </remarks>
    [HttpGet("{id:guid}")]
    [EndpointSummary("Buscar pedido por Id")]
    [EndpointDescription("Leitura direta do SQL (com cache opcional se configurado).")]
    [ProducesResponseType(typeof(OrderResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var r = await _query.GetByIdAsync(id, cancellationToken);
        if (!r.IsSuccess)
        {
            return NotFound(new { message = r.ErrorMessage });
        }

        return Ok(r.Value);
    }

    /// <summary>Lista pedidos paginados.</summary>
    /// <param name="page">Número da página (1-based).</param>
    /// <param name="pageSize">Quantidade de itens por página.</param>
    [HttpGet]
    [EndpointSummary("Listar pedidos")]
    [EndpointDescription("Retorna pedidos já persistidos pelo Worker, de forma paginada.")]
    [ProducesResponseType(typeof(PagedOrdersResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var r = await _query.GetPageAsync(page, pageSize, cancellationToken);
        if (!r.IsSuccess)
        {
            return BadRequest();
        }

        return Ok(r.Value);
    }
}
