using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Models;

public sealed class LoginForm
{
    [Required, StringLength(128)]
    public string UserName { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class MaterialForm
{
    public Guid MaterialId { get; set; }
    public Guid? ExpectedPartLotId { get; set; }
    public Guid RequestId { get; set; }
}

public abstract class QuantityForm
{
    [Required]
    public int? Good { get; set; }

    [Required]
    public int? Scrap { get; set; }
}

public class ReportForm : QuantityForm
{
    public Guid PartLotId { get; set; }
    public Guid RequestId { get; set; }
    public Guid? ExpectedShiftId { get; set; }
}

public sealed class MissingReportForm : ReportForm
{
    [Required]
    public DateTime? ProducedAtLocal { get; set; }

    [Required, StringLength(ProductionService.MaxReasonLength)]
    public string Reason { get; set; } = "";
}

public sealed class CorrectionForm : QuantityForm
{
    public Guid ReportId { get; set; }
    public Guid RequestId { get; set; }

    [Required]
    public int? ExpectedVersion { get; set; }

    [Required, StringLength(ProductionService.MaxReasonLength)]
    public string Reason { get; set; } = "";
}

public sealed class ConfigureInventoryForm
{
    public Guid WarehouseId { get; set; }

    [Required]
    public int? ExpectedActivityVersion { get; set; }
}

public sealed class CloseForm
{
    [Required]
    public int? ExpectedActivityVersion { get; set; }

    public bool Confirm { get; set; }

    [ModelBinder(BinderType = typeof(InvariantDecimalModelBinder))]
    public decimal? LaborCost { get; set; }
}
