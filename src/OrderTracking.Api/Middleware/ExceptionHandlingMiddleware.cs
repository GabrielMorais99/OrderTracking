// =============================================================================
// ExceptionHandlingMiddleware — Tratador global de erros da API.
// -----------------------------------------------------------------------------
// Captura qualquer exceção não tratada que escape dos controllers, registra
// com Serilog (aproveitando o CorrelationId já posto no LogContext) e devolve
// uma resposta padronizada no formato "application/problem+json" (RFC 7807).
// Importância: evita vazar stack trace para o cliente, padroniza o contrato
// de erro da API e mantém os logs úteis para operação.
// =============================================================================

namespace OrderTracking.Api.Middleware;

public sealed class ExceptionHandlingMiddleware : IMiddleware
{
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(ILogger<ExceptionHandlingMiddleware> logger)
    {
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro não tratado.");

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                title = "Erro interno do servidor",
                status = 500,
                detail = "Ocorreu um erro inesperado."
            }, context.RequestAborted);
        }
    }
}
