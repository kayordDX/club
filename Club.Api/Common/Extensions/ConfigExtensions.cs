using Club.Common.Config;

namespace Club.Common.Extensions;

public static class ConfigExtensions
{
    public static IServiceCollection ConfigureConfig(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.JwtOptionsKey));
        services.Configure<KeycloakConfig>(configuration.GetSection(KeycloakConfig.Key));
        services.Configure<EmailConfig>(configuration.GetSection("Email"));
        services.Configure<AppConfig>(configuration.GetSection("App"));
        services.Configure<PaymentConfig>(configuration.GetSection(PaymentConfig.Key));
        return services;
    }
}
