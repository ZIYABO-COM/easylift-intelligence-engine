namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>
/// P02 (EL-W02-04): READ-ONLY access to a customer's receivables for the exposure block. Same instance and snapshot
/// transaction as IIntelligenceReadStore. Only columns granted by integration/db/postgres/11_reader_grants_finance_p02_step4.sql.
/// Called only when the caller may see exposure (authorization before the read).
/// </summary>
public interface IIntelligenceFinanceReadStore
{
    Task<CustomerReceivables> GetCustomerReceivablesAsync(Guid customerId, CancellationToken ct);

    /// <summary>P02 (EL-W02-04): the company currency setting (null = none recorded).</summary>
    Task<string?> GetCompanyCurrencyAsync(CancellationToken ct);
}
