using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Authentication;

namespace UretimTakibi.Web.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = ErpKeyAuthentication.SchemeName)]
[IgnoreAntiforgeryToken]
[Route("api/erp/work-orders")]
public sealed class ErpWorkOrdersController(ErpOrderIntakeService service) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(4096)]
    public async Task<ActionResult<ErpWorkOrderReceipt>> Receive(ErpWorkOrder request, CancellationToken token)
    {
        var result = await service.ReceiveAsync(request, token);
        return result.Status switch
        {
            ErpIntakeStatus.Created => CreatedAtAction(nameof(OrdersController.Details), "Orders",
                new { id = result.Order!.Id }, result.Order),
            ErpIntakeStatus.Replayed => Ok(result.Order),
            ErpIntakeStatus.Conflict => Problem(statusCode: 409, title: "İş emri çakışması", detail: result.Message),
            ErpIntakeStatus.UnavailableRouting => Problem(statusCode: 422, title: "İş emri yönlendirmesi geçersiz", detail: result.Message),
            _ => Problem(statusCode: 400, title: "İş emri bilgileri geçersiz", detail: result.Message)
        };
    }
}
