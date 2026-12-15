using System.Security.Cryptography;
using System.Text;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>
/// P06 (EL-W06-03): what the caller may use in the portfolio queue (contract §3.1). Built by the controller from the
/// caller's permissions and the existing approval switches, with exactly the same rules as the P01 / P02 quotation
/// controller and the P04 order controller. A null source = not in scope: it is not queried and not counted.
/// </summary>
/// <param name="UserKey">The signed-in user's id (binds page tokens to the caller, contract §6).</param>
/// <param name="Quotations">P01 / P02 access, only with Intelligence.QuotationPreview.View + Sales.Quotations.View.</param>
/// <param name="Orders">P04 access, only with Intelligence.OrderPerformance.View + Sales.RentalOrders.View.</param>
public sealed record QueueAccess(string UserKey, PreviewAccess? Quotations, OrderPerformanceAccess? Orders)
{
    /// <summary>
    /// Hash of everything that changes what this caller's queue shows (contract §6, review clarification 01): user id,
    /// the queue and source capabilities and every permission / approval switch that changes a source result. Never
    /// sent anywhere; only compared inside the signed page token.
    /// </summary>
    public string AuthorizationFingerprint()
    {
        var q = Quotations;
        var o = Orders;
        var text = string.Join("|",
            "user=" + UserKey,
            "queue=1",
            q is null ? "q=-" : $"q={B(q.CanViewQuotations)}{B(q.CanViewRentalOrders)}{B(q.CanViewEquipment)}" +
                                $"{B(q.CanUseSupplierSupply)}{B(q.CanUseInvestorSupply)}{B(q.CanViewExposure)}{B(q.CanViewCosts)}",
            o is null ? "o=-" : $"o={B(o.CanViewRentalOrders)}{B(o.CanOpenInvoices)}{B(o.CanOpenTimesheets)}" +
                                $"{B(o.CanOpenSubRentals)}{B(o.AmountsAllowed)}{B(o.CostsAllowed)}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }

    private static char B(bool value) => value ? '1' : '0';
}
