using System.Text;
using EasyLift.API.Authorization;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyLift.API.Controllers.Intelligence;

/// <summary>
/// P04 (EL-W04-05): order performance preview for one rental order (billing coverage of the order's units by month).
/// Permission: Intelligence.OrderPerformance.View (EndpointPermissionMap). Feature flag: Intelligence:Enabled.
/// Transient and read-only: nothing is saved and no EasyLift record changes.
/// </summary>
[ApiController]
[Route("api/intelligence/v1/rental-orders")]
[Authorize]
public sealed class IntelligenceRentalOrdersController : ControllerBase
{
    public const int MaxBodyBytes = 4 * 1024;

    private readonly IConfiguration _configuration;

    public IntelligenceRentalOrdersController(IConfiguration configuration) => _configuration = configuration;

    [HttpPost("{orderId:guid}/performance:preview")]
    public async Task<IActionResult> Preview(Guid orderId, CancellationToken cancellationToken)
    {
        // Feature off: the endpoint behaves as if it does not exist.
        var service = HttpContext.RequestServices.GetService<IOrderPerformancePreviewService>();
        if (!_configuration.GetValue<bool>("Intelligence:Enabled") || service is null)
            return NotFound();

        Response.Headers.CacheControl = "no-store";

        var body = await ReadBodyAsync(cancellationToken);
        if (body is null)
            return Json(400, new ProblemDto
            {
                CorrelationId = Guid.NewGuid(),
                Code = "invalid_request",
                Message = $"The request body must be at most {MaxBodyBytes} bytes."
            });

        var access = new OrderPerformanceAccess(
            CanViewRentalOrders: HttpContext.HasPermission("Sales.RentalOrders.View"),
            CanOpenInvoices: HttpContext.HasPermission("Finance.Invoices.View"),
            CanOpenTimesheets: HttpContext.HasPermission("Operations.Timesheets.View"),
            CanOpenSubRentals: HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
            // Contract section 7 (EL-D09 fallback): both switches are OFF by default; even when on, the finance
            // view permission is required. Restricted values are not read otherwise.
            AmountsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:AmountsApproved")
                            && HttpContext.HasPermission("Finance.Invoices.View"),
            CostsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:CostsApproved")
                          && HttpContext.HasPermission("Finance.VendorBills.View"));

        var outcome = await service.PreviewAsync(orderId, body, access, cancellationToken);
        return Json(outcome.StatusCode, outcome.Body);
    }

    /// <summary>Reads at most MaxBodyBytes; null when the body is larger.</summary>
    private async Task<string?> ReadBodyAsync(CancellationToken ct)
    {
        if (Request.ContentLength > MaxBodyBytes) return null;

        using var buffer = new MemoryStream();
        var chunk = new byte[1024];
        int read;
        while ((read = await Request.Body.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBodyBytes) return null;
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static JsonResult Json(int status, object body)
        => new(body, IntelligenceJson.Options) { StatusCode = status, ContentType = "application/json" };
}
