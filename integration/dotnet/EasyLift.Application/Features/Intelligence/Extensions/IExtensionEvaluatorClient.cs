using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// P05 (EL-W05-03): calls the private evaluator's order-extension route. Implemented in Infrastructure.
/// Throws <see cref="EvaluatorUnavailableException"/> (same as the quotation and order clients) when no usable answer comes back.
/// </summary>
public interface IExtensionEvaluatorClient
{
    Task<OrderExtensionEvaluation> EvaluateAsync(OrderExtensionInput input, CancellationToken ct);
}
