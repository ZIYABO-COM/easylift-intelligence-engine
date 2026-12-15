using System.Security.Claims;
using System.Text;
using EasyLift.API.Authorization;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Queue;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyLift.API.Controllers.Intelligence;

/// <summary>
/// P06 portfolio review queue (docs/P06/P06_Portfolio_Queue_Contract_v1.md).
/// Permission: Intelligence.PortfolioQueue.View (EndpointPermissionMap key IntelligencePortfolioQueue.Query, never "*").
/// Feature flag: Intelligence:Enabled. Read-only and transient: nothing is stored and no EasyLift record changes.
/// The source capabilities and their field scope are built with EXACTLY the rules of the P01 / P02 quotation controller
/// and the P04 order controller, so a finding exists for the caller only if the caller's own detail page would show it.
/// </summary>
[ApiController]
[Route("api/intelligence/v1")]
[Authorize]
public sealed class IntelligencePortfolioQueueController : ControllerBase
{
    public const int MaxBodyBytes = 4 * 1024;

    private readonly IConfiguration _configuration;

    public IntelligencePortfolioQueueController(IConfiguration configuration) => _configuration = configuration;

    [HttpPost("portfolio-queue:query")]
    public async Task<IActionResult> Query(CancellationToken cancellationToken)
    {
        // Feature off: the endpoint behaves as if it does not exist.
        var service = HttpContext.RequestServices.GetService<IPortfolioQueueService>();
        if (!_configuration.GetValue<bool>("Intelligence:Enabled") || service is null)
            return NotFound();

        Response.Headers.CacheControl = "no-store";

        // The endpoint map already requires the queue permission; checked again here (default deny).
        if (!HttpContext.HasPermission("Intelligence.PortfolioQueue.View"))
            return Json(403, QueueProblem("forbidden", "You need the permission Intelligence.PortfolioQueue.View to use the review queue."));

        var userKey = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                      ?? User.FindFirst("sub")?.Value
                      ?? User.FindFirst("userId")?.Value
                      ?? User.FindFirst("uid")?.Value;
        if (string.IsNullOrWhiteSpace(userKey))
            return Json(403, QueueProblem("forbidden", "Your sign-in does not carry a user id, so the review queue cannot be shown."));

        var body = await ReadBodyAsync(cancellationToken);
        if (body is null)
            return Json(400, QueueProblem("invalid_request", $"The request body must be at most {MaxBodyBytes} bytes."));

        // Quotation source (contract §3.1): queue + Intelligence.QuotationPreview.View + Sales.Quotations.View.
        // Same PreviewAccess as IntelligenceQuotationsController (P02 switches off by default).
        var canViewQuotations = HttpContext.HasPermission("Sales.Quotations.View");
        var quotations = HttpContext.HasPermission("Intelligence.QuotationPreview.View") && canViewQuotations
            ? new PreviewAccess(
                CanViewQuotations: true,
                CanViewRentalOrders: HttpContext.HasPermission("Sales.RentalOrders.View"),
                CanViewEquipment: HttpContext.HasPermission("Operations.Equipment.View"))
            {
                CanUseSupplierSupply = HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
                CanUseInvestorSupply = HttpContext.HasPermission("Purchase.Investors.View"),
                CanViewExposure = _configuration.GetValue<bool>("Intelligence:FieldScope:ExposureApproved")
                                  && HttpContext.HasPermission("Finance.CustomerStatement.View"),
                CanViewCosts = _configuration.GetValue<bool>("Intelligence:FieldScope:CostsApproved")
                               && HttpContext.HasPermission("Finance.VendorBills.View")
            }
            : null;

        // Order source (contract §3.1): queue + Intelligence.OrderPerformance.View + Sales.RentalOrders.View.
        // Same OrderPerformanceAccess as IntelligenceRentalOrdersController (amount / cost switches off by default).
        var canViewOrders = HttpContext.HasPermission("Sales.RentalOrders.View");
        var orders = HttpContext.HasPermission("Intelligence.OrderPerformance.View") && canViewOrders
            ? new OrderPerformanceAccess(
                CanViewRentalOrders: true,
                CanOpenInvoices: HttpContext.HasPermission("Finance.Invoices.View"),
                CanOpenTimesheets: HttpContext.HasPermission("Operations.Timesheets.View"),
                CanOpenSubRentals: HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
                AmountsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:AmountsApproved")
                                && HttpContext.HasPermission("Finance.Invoices.View"),
                CostsAllowed: _configuration.GetValue<bool>("Intelligence:OrderPerformance:CostsApproved")
                              && HttpContext.HasPermission("Finance.VendorBills.View"))
            : null;

        var outcome = await service.QueryAsync(body, new QueueAccess(userKey, quotations, orders), cancellationToken);
        return Json(outcome.StatusCode, outcome.Body);
    }

    private static ProblemDto QueueProblem(string code, string message)
        => new() { CorrelationId = Guid.NewGuid(), Code = code, Message = message };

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

    // Intelligence messages use their own JSON settings (null fields kept, camelCase), not EasyLift's MVC settings.
    private static JsonResult Json(int status, object body)
        => new(body, IntelligenceJson.Options) { StatusCode = status, ContentType = "application/json" };
}
