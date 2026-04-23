// =============================================================================
// Program.cs — Bootstrap da API OrderTracking
// -----------------------------------------------------------------------------
// Este é o ponto de entrada do processo HTTP. Aqui registramos logs, telemetria,
// injeção de dependência das camadas Application/Infrastructure, middlewares,
// CORS para o frontend React (localhost:3000), health checks e o Swagger.
// Segue o desenho Clean Architecture: este projeto só "compõe" — a regra de
// negócio vive em OrderTracking.Application e OrderTracking.Domain.
// =============================================================================

using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Api.Middleware;
using OrderTracking.Application;
using OrderTracking.Infrastructure;
using OrderTracking.Infrastructure.Persistence;
using Serilog;

// Cria o builder do ASP.NET Core já com Configuration, Environment e DI padrão.
var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------------
// Serilog — log estruturado (console + arquivo rotativo por dia).
// Importância: rastreabilidade operacional. Cada log carrega CorrelationId,
// MachineName e EnvironmentName, o que permite correlacionar um request HTTP
// com a publicação na fila e o consumo feito pelo Worker.
// -----------------------------------------------------------------------------
builder.Host.UseSerilog((ctx, _, logger) =>
{
    logger
        .ReadFrom.Configuration(ctx.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithEnvironmentName()
        .WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}")
        .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7);
});

// -----------------------------------------------------------------------------
// OpenTelemetry — tracing e métricas exportados via OTLP (opcional).
// Importância: observabilidade em produção (traces ASP.NET/Http e métricas de
// runtime). Pode ser desligado pela configuração OpenTelemetry:Enabled quando
// não houver um coletor disponível (ex.: ambiente local sem Jaeger/Grafana).
// -----------------------------------------------------------------------------
if (builder.Configuration.GetValue("OpenTelemetry:Enabled", true))
{
    builder.Services.AddOpenTelemetry()
        .WithTracing(t => t
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("OrderTracking.Api"))
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddOtlpExporter())
        .WithMetrics(m => m
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("OrderTracking.Api"))
            .AddRuntimeInstrumentation()
            .AddAspNetCoreInstrumentation()
            .AddOtlpExporter());
}

// Registra os serviços das camadas de aplicação (casos de uso/validadores)
// e infraestrutura (EF Core, RabbitMQ, Mongo opcional). A API só "usa" essas
// abstrações — toda a regra real fica nos projetos Application/Infrastructure.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Middlewares de infraestrutura HTTP registrados como singletons.
builder.Services.AddSingleton<CorrelationIdMiddleware>();
builder.Services.AddSingleton<ExceptionHandlingMiddleware>();

// Controllers MVC com JSON em camelCase e omitindo propriedades nulas ao serializar.
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// Swagger/OpenAPI — documenta o contrato para o front e para o time.
// Título em português para aparecer traduzido na UI do Swagger.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new()
{
    Title = "API de Rastreamento de Pedidos",
    Version = "v1",
    Description = "Serviço responsável por receber pedidos via HTTP e enfileirá-los "
                 + "para processamento assíncrono pelo Worker."
}));

// Health checks (/health) — útil para orquestradores (Docker/Kubernetes) saberem
// se o processo está de pé e se dependências críticas (SQL/Rabbit) respondem.
builder.Services.AddHealthChecks()
    .AddAppHealthChecks(builder.Configuration);

// CORS libera o frontend React (Vite dev em localhost:3000) a chamar a API.
// Em produção essa lista seria o domínio real da aplicação web.
builder.Services.AddCors(p =>
{
    p.AddPolicy("fe", c =>
    {
        c.WithOrigins("http://localhost:3000", "http://127.0.0.1:3000")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// -----------------------------------------------------------------------------
// Migrations automáticas na subida da API.
// Importância: no docker-compose o SQL sobe quase ao mesmo tempo que a API.
// O retry trata condições de corrida típicas quando duas instâncias tentam
// criar o banco simultaneamente (erros SQL 1801 = DB já existe e 2714 = objeto
// duplicado). Sem isso a API falharia na primeira tentativa.
// -----------------------------------------------------------------------------
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    if (db.Database.IsRelational())
    {
        const int maxAttempts = 30;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync();
                break;
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 1801)
            {
                // Outro processo (Worker) criou o DB entre nosso Exists() e nosso CREATE.
                // Zeramos o pool do SqlClient para que a próxima checagem de existência
                // enxergue o DB já criado e o MigrateAsync pule a etapa de criação.
                if (attempt == maxAttempts) throw;
                startupLogger.LogWarning(
                    "DB criado por outro processo (1801). Limpando pool. Tentativa {Attempt}/{Max}.",
                    attempt, maxAttempts);
                Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 2714)
            {
                // Objeto já existe — o outro processo já aplicou as migrations. Ok.
                startupLogger.LogInformation(
                    "Migrations já aplicadas por outro processo (2714). Prosseguindo.");
                break;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                startupLogger.LogWarning(ex,
                    "Falha ao conectar no SQL para aplicar migrations. Tentativa {Attempt}/{Max}. Aguardando...",
                    attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }
}

// Swagger UI só é exposta em ambiente de desenvolvimento.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Ordem dos middlewares (importa!):
// 1) Log por request do Serilog;
// 2) Correlation-Id (garante rastreabilidade ponta a ponta);
// 3) Tratamento global de exceção (devolve problem+json padronizado);
// 4) CORS (habilita o front React);
// 5) Roteamento para os Controllers e endpoints de health/redirecionamento.
app.UseSerilogRequestLogging();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("fe");
app.MapControllers();
app.MapHealthChecks("/health");

// Raiz "/" redireciona direto para a UI do Swagger — facilita a demo.
app.MapGet("/", () => Results.Redirect("/swagger"))
   .WithTags("Sistema")
   .WithSummary("Redireciona para o Swagger");

app.Run();

// Classe parcial exposta apenas para permitir que o projeto de testes de
// integração (WebApplicationFactory<Program>) consiga referenciar a API.
public partial class Program { }
