using System.Text;
using EasyLift.API.Authorization;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EasyLift.API.Controllers.Intelligence;

/// <summary>
/// Rental Decision preview for one quotation revision (P01 owned fleet; P02 adds investor and supplier supply).
/// Permission: Intelligence.QuotationPreview.View (EndpointPermissionMap). Feature flag: Intelligence:Enabled.
/// Transient and read-only: nothing is saved and no EasyLift record changes.
/// </summary>
[ApiController]
[Route("api/intelligence/v1/quotations")]
[Authorize]
public sealed class IntelligenceQuotationsController : ControllerBase
{
    public const int MaxBodyBytes = 4 * 1024;

    private readonly IConfiguration _configuration;

    public IntelligenceQuotationsController(IConfiguration configuration) => _configuration = configuration;

    [HttpPost("{quotationId:guid}/assessments:preview")]
    public async Task<IActionResult> Preview(Guid quotationId, CancellationToken cancellationToken)
    {
        // Feature off: the endpoint behaves as if it does not exist.
        var service = HttpContext.RequestServices.GetService<IQuotationPreviewService>();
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

        var access = new PreviewAccess(
            CanViewQuotations: HttpContext.HasPermission("Sales.Quotations.View"),
            CanViewRentalOrders: HttpContext.HasPermission("Sales.RentalOrders.View"),
            CanViewEquipment: HttpContext.HasPermission("Operations.Equipment.View"))
        {
            // P02: supply sources follow the existing ERP view permissions (no new permission keys).
            CanUseSupplierSupply = HttpContext.HasPermission("Purchase.SubRentalOrders.View"),
            CanUseInvestorSupply = HttpContext.HasPermission("Purchase.Investors.View"),
            // P02 (EL-W02-04): exposure is withheld until the field scope is validated (CVQ P02-F5). The switch is
            // off by default; even when on, Finance.CustomerStatement.View is required.
            CanViewExposure = _configuration.GetValue<bool>("Intelligence:FieldScope:ExposureApproved")
                              && HttpContext.HasPermission("Finance.CustomerStatement.View"),
            // P02 (EL-W02-04): costs withheld until the field scope is validated (CVQ P02-F4); switch off by default.
            CanViewCosts = _configuration.GetValue<bool>("Intelligence:FieldScope:CostsApproved")
                           && HttpContext.HasPermission("Finance.VendorBills.View")
        };

        var outcome = await service.PreviewAsync(quotationId, body, access, cancellationToken);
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

    // Intelligence messages use their own JSON settings (null fields kept, camelCase), not EasyLift's MVC settings.
    private static JsonResult Json(int status, object body)
        => new(body, IntelligenceJson.Options) { StatusCode = status, ContentType = "application/json" };
}
