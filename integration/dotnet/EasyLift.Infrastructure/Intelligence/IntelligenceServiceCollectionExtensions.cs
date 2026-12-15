using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// Registers the Intelligence services (P01).
/// Program.cs calls AddIntelligence(...) ONLY when Intelligence:Enabled = true.
/// When the feature is off, none of these services exist.
/// </summary>
public static class IntelligenceServiceCollectionExtensions
{
    /// <summary>Everything the quotation preview needs: read-only data access, the private evaluator client
    /// and the preview service.</summary>
    public static IServiceCollection AddIntelligence(
        this IServiceCollection services, IConfiguration configuration, string provider)
    {
        services.AddIntelligenceReadAccess(configuration, provider);

        if (!Uri.TryCreate(configuration["Intelligence:EvaluatorBaseUrl"], UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException(
                "Intelligence is enabled but Intelligence:EvaluatorBaseUrl is not a valid http(s) address of the private evaluator.");

        var token = configuration["Intelligence:EvaluatorToken"];
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException(
                "Intelligence is enabled but Intelligence:EvaluatorToken is not set (fail closed). Set it as an environment variable, never in a committed file.");

        var timeoutSeconds = int.TryParse(configuration["Intelligence:EvaluatorTimeoutSeconds"], out var t) && t is > 0 and <= 30 ? t : 5;

        services.AddSingleton<IIntelligenceEvaluatorClient>(_ => new EvaluatorHttpClient(
            new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(timeoutSeconds) }, token));
        services.AddSingleton<EasyLift.Application.Features.Intelligence.Orders.IOrderEvaluatorClient>(_ => new OrderEvaluatorHttpClient(
            new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(timeoutSeconds) }, token));   // P04
        services.AddSingleton<EasyLift.Application.Features.Intelligence.Extensions.IExtensionEvaluatorClient>(_ => new ExtensionEvaluatorHttpClient(
            new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(timeoutSeconds) }, token));   // P05
        services.AddSingleton<EasyLift.Application.Features.Intelligence.Queue.IQueueEvaluatorClient>(_ => new QueueEvaluatorHttpClient(
            new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(timeoutSeconds) }, token));   // P06
        // P06: page-token key derived from a server-only secret (the reader connection string), never sent to the evaluator.
        services.AddSingleton(EasyLift.Application.Features.Intelligence.Queue.QueuePageTokens.FromServerSecret(
            configuration.GetConnectionString("IntelligenceReader")!));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IQuotationPreviewService, QuotationPreviewService>();
        services.AddScoped<EasyLift.Application.Features.Intelligence.Orders.IOrderPerformancePreviewService,
            EasyLift.Application.Features.Intelligence.Orders.OrderPerformancePreviewService>();   // P04
        services.AddScoped<EasyLift.Application.Features.Intelligence.Extensions.IOrderExtensionPreviewService,
            EasyLift.Application.Features.Intelligence.Extensions.OrderExtensionPreviewService>();   // P05
        services.AddScoped<EasyLift.Application.Features.Intelligence.Queue.IPortfolioQueueService,
            EasyLift.Application.Features.Intelligence.Queue.PortfolioQueueService>();   // P06
        return services;
    }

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

        // One scoped instance serves both interfaces, so P02 supply reads share the P01 snapshot transaction.
        services.AddScoped<IntelligenceReadStore>();
        services.AddScoped<IIntelligenceReadStore>(sp => sp.GetRequiredService<IntelligenceReadStore>());
        services.AddScoped<IIntelligenceSupplyReadStore>(sp => sp.GetRequiredService<IntelligenceReadStore>());
        services.AddScoped<IIntelligenceFinanceReadStore>(sp => sp.GetRequiredService<IntelligenceReadStore>());
        services.AddScoped<IIntelligenceOrderReadStore>(sp => sp.GetRequiredService<IntelligenceReadStore>());   // P04
        services.AddScoped<IIntelligenceExtensionReadStore>(sp => sp.GetRequiredService<IntelligenceReadStore>());   // P05
        services.AddScoped<IIntelligenceQueueReadStore, IntelligenceQueueReadStore>();   // P06 (same scoped DbContext = same snapshot)
        return services;
    }
}
