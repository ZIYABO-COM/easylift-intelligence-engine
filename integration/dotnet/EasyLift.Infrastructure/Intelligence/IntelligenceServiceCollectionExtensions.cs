using EasyLift.Application.Features.Intelligence.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// Registers the Intelligence read-only data access (P01).
/// Called from Program.cs ONLY when Intelligence:Enabled = true.
/// </summary>
public static class IntelligenceServiceCollectionExtensions
{
    public static IServiceCollection AddIntelligenceReadAccess(
        this IServiceCollection services, IConfiguration configuration, string provider)
    {
        var readerConnection = configuration.GetConnectionString("IntelligenceReader");
        if (string.IsNullOrWhiteSpace(readerConnection))
            throw new InvalidOperationException(
                "Intelligence is enabled but ConnectionStrings:IntelligenceReader is not set. " +
                "Use the read-only reader login (easylift_intel_reader), never the main ERP login.");

        // Safety: refuse to start if someone pasted the main ERP connection string here.
        var mainConnection = provider == "SqlServer"
            ? configuration.GetConnectionString("SqlServer")
            : configuration["PostgresConnectionString"];
        if (!string.IsNullOrWhiteSpace(mainConnection) &&
            string.Equals(readerConnection.Trim(), mainConnection.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "ConnectionStrings:IntelligenceReader must not be the main ERP connection string. " +
                "Use the read-only reader login.");

        services.AddDbContext<IntelligenceReadDbContext>(options =>
        {
            switch (provider)
            {
                case "PostgreSQL":
                    options.UseNpgsql(readerConnection);
                    break;
                case "SqlServer":
                    options.UseSqlServer(readerConnection);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Intelligence: unsupported DatabaseSettings:Provider '{provider}'.");
            }
            options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        });

        services.AddScoped<IIntelligenceReadStore, IntelligenceReadStore>();
        return services;
    }
}