using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>P06 (EL-W06-03): private evaluator call POST /internal/v1/portfolio-queue:evaluate (service token, bounded).</summary>
public interface IQueueEvaluatorClient
{
    Task<PortfolioQueueEvaluation> EvaluateAsync(PortfolioQueueInput input, CancellationToken ct);
}
