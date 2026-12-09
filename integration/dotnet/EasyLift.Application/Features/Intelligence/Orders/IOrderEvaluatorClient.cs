using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Orders;

/// <summary>
/// P04 (EL-W04-03): calls the private evaluator's order-performance route. Implemented in Infrastructure.
/// Throws <see cref="EvaluatorUnavailableException"/> (same as the quotation client) when no usable answer comes back.
/// </summary>
public interface IOrderEvaluatorClient
{
    Task<OrderPerformanceEvaluation> EvaluateAsync(OrderPerformanceInput input, CancellationToken ct);
}
