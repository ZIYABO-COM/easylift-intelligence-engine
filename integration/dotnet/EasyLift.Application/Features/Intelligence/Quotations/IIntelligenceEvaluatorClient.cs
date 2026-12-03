using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>Calls the private Python evaluator. Implemented in Infrastructure.</summary>
public interface IIntelligenceEvaluatorClient
{
    /// <summary>Returns the evaluator's result, or throws <see cref="EvaluatorUnavailableException"/>.</summary>
    Task<EvaluationResult> EvaluateAsync(EvaluationInput input, CancellationToken ct);
}

/// <summary>The evaluator could not give a usable answer (down, timeout, bad status or unreadable body).</summary>
public sealed class EvaluatorUnavailableException : Exception
{
    public EvaluatorUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}