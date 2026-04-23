using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OrderTracking.Application;
using OrderTracking.Infrastructure;
using OrderTracking.Infrastructure.Persistence;
using OrderTracking.Worker;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((_, c) => c
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithEnvironmentName()
    .WriteTo.Console(
        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}")
    .WriteTo.File("logs/worker-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7));

if (builder.Configuration.GetValue("OpenTelemetry:Enabled", true))
{
    builder.Services.AddOpenTelemetry()
        .WithTracing(t => t
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("OrderTracking.Worker"))
            .AddSource("OrderTracking.Worker")
            .AddHttpClientInstrumentation()
            .AddOtlpExporter())
        .WithMetrics(m => m
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("OrderTracking.Worker"))
            .AddRuntimeInstrumentation()
            .AddOtlpExporter());
}

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<OrderQueueConsumer>();

var host = builder.Build();

await using (var scope = host.Services.CreateAsyncScope())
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
                // A API criou o DB entre nosso Exists() e nosso CREATE. Limpamos o
                // pool para a próxima tentativa enxergar o DB e pular o CREATE.
                if (attempt == maxAttempts) throw;
                startupLogger.LogWarning(
                    "DB criado por outro processo (1801). Limpando pool. Tentativa {Attempt}/{Max}.",
                    attempt, maxAttempts);
                Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 2714)
            {
                // Objeto já existe — a API já aplicou as migrations. Ok.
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

await host.RunAsync();
