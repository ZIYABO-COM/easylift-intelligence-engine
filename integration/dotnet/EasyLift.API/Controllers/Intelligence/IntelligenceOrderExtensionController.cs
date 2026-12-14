using System.Text;
using EasyLift.API.Authorization;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Application.Features.Intelligence.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyLift.API.Controllers.Intelligence;

/// <summary>
/// P05 (EL-W05-05): extension preview for one rental order — would extending the order's last rental day conflict with
/// other commitments of its units? Permission: Intelligence.OrderExtension.View (EndpointPermissionMap, default deny).
/// Feature flag: Intelligence:Enabled. Transient and read-only: the proposed day is never saved; no extension,
/// reservation, price or other EasyLift record is created or changed.
/// </summary>
[ApiController]
[Route("api/intelligence/v1/rental-orders")]
[Authorize]
public sealed class IntelligenceOrderExtensionController : ControllerBase
{
    public const int MaxBodyBytes = 4 * 1024;

    private readonly IConfiguration _configuration;

    public IntelligenceOrderExtensionController(IConfiguration configuration) => _configuration = configuration;

    [HttpPost("{orderId:guid}/extension:preview")]
    public async Task<IActionResult> Preview(Guid orderId, CancellationToken cancellationToken)
    {
        // Feature off: the endpoint behaves as if it does not exist.
        var service = HttpContext.RequestServices.GetService<IOrderExtensionPreviewService>();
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

        var canViewOrders = HttpContext.HasPermission("Sales.RentalOrders.View");
        var access = new ExtensionAccess(
            CanViewRentalOrders: canViewOrders,
            // Contract §7 level B: default-off access-owner switch (P05-B1) AND the order view permission, which is the
            // ERP's own access rule for opening an order at ERP 273a07b (no record scope exists there).
            OtherOrderIdentityAllowed: _configuration.GetValue<bool>("Intelligence:OrderExtension:OtherOrderIdentityApproved") && canViewOrders,
            CanOpenEquipment: HttpContext.HasPermission("Operations.Equipment.View"),
            CanViewSubRentals: HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
            // History = the accepted P04 result with P04's own permission and field scope (same rules as the P04 controller).
            History: HttpContext.HasPermission("Intelligence.OrderPerformance.View")
                ? new OrderPerformanceAccess(
                    CanViewRentalOrders: canViewOrders,
                    CanOpenInvoices: HttpContext.HasPermission("Finance.Invoices.View"),
                    CanOpenTimesheets: HttpContext.HasPermission("Operations.Timesheets.View"),
                    CanOpenSubRentals: HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
                    AmountsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:AmountsApproved")
                                    && HttpContext.HasPermission("Finance.Invoices.View"),
                    CostsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:CostsApproved")
                                  && HttpContext.HasPermission("Finance.VendorBills.View"))
                : null);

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
