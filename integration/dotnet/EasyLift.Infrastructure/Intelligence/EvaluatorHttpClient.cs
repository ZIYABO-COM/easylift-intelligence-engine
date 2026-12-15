using System.Net;
using System.Text;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// Calls the private Python evaluator (POST /internal/v1/quotation-assessments:evaluate) with the
/// service token. Bounded: timeout and maximum answer size. Never forwards the user's token.
/// </summary>
public sealed class EvaluatorHttpClient : IIntelligenceEvaluatorClient
{
    public const int MaxResponseBytes = 512 * 1024;
    private static readonly Uri EvaluatePath = new("/internal/v1/quotation-assessments:evaluate", UriKind.Relative);

    private readonly HttpClient _http;
    private readonly string _serviceToken;

    public EvaluatorHttpClient(HttpClient http, string serviceToken)
    {
        _http = http;
        _serviceToken = serviceToken;
    }

    public Task<EvaluationResult> EvaluateAsync(EvaluationInput input, CancellationToken ct)
        => PostAsync<EvaluationInput, EvaluationResult>(_http, _serviceToken, EvaluatePath, input, ct);

    /// <summary>Bounded POST to the private evaluator (shared with the P04 order client).</summary>
    internal static async Task<TOut> PostAsync<TIn, TOut>(HttpClient http, string serviceToken, Uri path, TIn input, CancellationToken ct)
        where TOut : class
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(http.BaseAddress!, path));
            request.Headers.Add("X-Service-Token", serviceToken);
            request.Content = new StringContent(
                JsonSerializer.Serialize(input, IntelligenceJson.Options), Encoding.UTF8, "application/json");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new EvaluatorUnavailableException($"Evaluator answered HTTP {(int)response.StatusCode}.");

            var body = await ReadBoundedAsync(response.Content, ct);
            return JsonSerializer.Deserialize<TOut>(body, IntelligenceJson.Options)
                   ?? throw new EvaluatorUnavailableException("Evaluator answered with an empty body.");
        }
        catch (EvaluatorUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Connection refused, timeout, invalid JSON, unknown or missing fields ...
            throw new EvaluatorUnavailableException("Evaluator call failed.", ex);
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
            throw new EvaluatorUnavailableException("Evaluator answer is too large.");

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxResponseBytes)
                throw new EvaluatorUnavailableException("Evaluator answer is too large.");
        }
        return buffer.ToArray();
    }
}

/// <summary>P04 (EL-W04-03): POST /internal/v1/order-performance:evaluate, same token, timeout and size bound.</summary>
public sealed class OrderEvaluatorHttpClient : EasyLift.Application.Features.Intelligence.Orders.IOrderEvaluatorClient
{
    private static readonly Uri EvaluatePath = new("/internal/v1/order-performance:evaluate", UriKind.Relative);
    private readonly HttpClient _http;
    private readonly string _serviceToken;

    public OrderEvaluatorHttpClient(HttpClient http, string serviceToken)
    {
        _http = http;
        _serviceToken = serviceToken;
    }

    public Task<OrderPerformanceEvaluation> EvaluateAsync(OrderPerformanceInput input, CancellationToken ct)
        => EvaluatorHttpClient.PostAsync<OrderPerformanceInput, OrderPerformanceEvaluation>(_http, _serviceToken, EvaluatePath, input, ct);
}

/// <summary>P05 (EL-W05-03): POST /internal/v1/order-extension:evaluate, same token, timeout and size bound.</summary>
public sealed class ExtensionEvaluatorHttpClient : EasyLift.Application.Features.Intelligence.Extensions.IExtensionEvaluatorClient
{
    private static readonly Uri EvaluatePath = new("/internal/v1/order-extension:evaluate", UriKind.Relative);
    private readonly HttpClient _http;
    private readonly string _serviceToken;

    public ExtensionEvaluatorHttpClient(HttpClient http, string serviceToken)
    {
        _http = http;
        _serviceToken = serviceToken;
    }

    public Task<OrderExtensionEvaluation> EvaluateAsync(OrderExtensionInput input, CancellationToken ct)
        => EvaluatorHttpClient.PostAsync<OrderExtensionInput, OrderExtensionEvaluation>(_http, _serviceToken, EvaluatePath, input, ct);
}

/// <summary>P06 (EL-W06-03): POST /internal/v1/portfolio-queue:evaluate, same token, timeout and size bound.</summary>
public sealed class QueueEvaluatorHttpClient : EasyLift.Application.Features.Intelligence.Queue.IQueueEvaluatorClient
{
    private static readonly Uri EvaluatePath = new("/internal/v1/portfolio-queue:evaluate", UriKind.Relative);
    private readonly HttpClient _http;
    private readonly string _serviceToken;

    public QueueEvaluatorHttpClient(HttpClient http, string serviceToken)
    {
        _http = http;
        _serviceToken = serviceToken;
    }

    public Task<PortfolioQueueEvaluation> EvaluateAsync(PortfolioQueueInput input, CancellationToken ct)
        => EvaluatorHttpClient.PostAsync<PortfolioQueueInput, PortfolioQueueEvaluation>(_http, _serviceToken, EvaluatePath, input, ct);
}
