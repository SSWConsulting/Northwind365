using Microsoft.Extensions.DependencyInjection;
using Northwind.Application.Common.Behaviours;

namespace Northwind.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var applicationAssembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(applicationAssembly, includeInternalTypes: true);

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(applicationAssembly);

            // NOTE: MediatR does not auto-register request pre-processors during assembly scanning
            config.AddOpenRequestPreProcessor(typeof(LoggingBehaviour<>));

            config.AddOpenBehavior(typeof(UnhandledExceptionBehaviour<,>));
            config.AddOpenBehavior(typeof(ValidationErrorOrResultBehavior<,>));
            config.AddOpenBehavior(typeof(PerformanceBehaviour<,>));
        });

        return services;
    }
}
