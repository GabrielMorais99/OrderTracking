using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using OrderTracking.Application.Abstractions;
using OrderTracking.Application.Services;
using OrderTracking.Application.Validators;

namespace OrderTracking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateOrderRequestValidator>();
        services.AddScoped<IOrderCommandService, OrderCommandService>();
        services.AddScoped<IOrderQueryService, OrderQueryService>();
        services.AddScoped<IOrderPersistenceService, OrderPersistenceService>();
        return services;
    }
}
