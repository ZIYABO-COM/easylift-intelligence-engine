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

    public async Task<EvaluationResult> EvaluateAsync(EvaluationInput input, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_http.BaseAddress!, EvaluatePath));
            request.Headers.Add("X-Service-Token", _serviceToken);
            request.Content = new StringContent(
                JsonSerializer.Serialize(input, IntelligenceJson.Options), Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new EvaluatorUnavailableException($"Evaluator answered HTTP {(int)response.StatusCode}.");

            var body = await ReadBoundedAsync(response.Content, ct);
            return JsonSerializer.Deserialize<EvaluationResult>(body, IntelligenceJson.Options)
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