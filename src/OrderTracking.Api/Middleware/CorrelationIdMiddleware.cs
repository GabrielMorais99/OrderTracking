// =============================================================================
// CorrelationIdMiddleware — Rastreabilidade por requisição.
// -----------------------------------------------------------------------------
// Lê (ou gera) o header "X-Correlation-Id" em cada request HTTP, propaga o
// valor para os logs do Serilog (via LogContext) e também para o corpo da
// mensagem publicada na fila. Importância: permite seguir o mesmo pedido
// através dos logs da API -> mensagem no RabbitMQ -> processamento no Worker
// -> INSERT no SQL. Sem isto, investigar um problema em produção ficaria
// praticamente impossível.
// =============================================================================

using Serilog.Context;

namespace OrderTracking.Api.Middleware;

public sealed class CorrelationIdMiddleware : IMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Headers.TryGetValue(HeaderName, out var h) ||
            string.IsNullOrWhiteSpace(h.ToString()))
        {
            h = Guid.NewGuid().ToString("D");
        }

        var id = h.ToString().Trim();

        context.Response.Headers[HeaderName] = id;
        context.Items[ItemKey] = id;

        using (LogContext.PushProperty("CorrelationId", id))
        using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
        {
            await next(context);
        }
    }
}
