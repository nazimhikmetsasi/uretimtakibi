using System.ComponentModel.DataAnnotations;
using System.Globalization;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Models;

public sealed class ShiftBreakForm
{
    public int? FromMinute { get; set; }
    public int? ToMinute { get; set; }
}

public sealed class ShiftTemplateForm
{
    [Required, StringLength(ShiftSchedulingService.MaximumTemplateNameLength)]
    public string Name { get; set; } = "";
    public TimeOnly? StartsAtLocal { get; set; }
    public int? DurationMinutes { get; set; }
    public List<ShiftBreakForm> Breaks { get; set; } = [];
}

public sealed class OpenShiftForm
{
    public Guid TemplateId { get; set; }
    public Guid? ExistingShiftId { get; set; }
    public DateOnly? ShiftDate { get; set; }
}

public sealed class ShiftPlanForm
{
    public int? ExpectedVersion { get; set; }
    public DateTime? StartsAtLocal { get; set; }
    public DateTime? EndsAtLocal { get; set; }
    public List<ShiftBreakForm> Breaks { get; set; } = [];
    [Required, StringLength(ProductionService.MaxReasonLength)]
    public string Reason { get; set; } = "";
}

public class StartDowntimeForm
{
    public Guid RequestId { get; set; }
    public DowntimeCause? Cause { get; set; }
    [StringLength(ProductionService.MaxReasonLength)]
    public string? Detail { get; set; }
}

public sealed class MissingDowntimeForm : StartDowntimeForm
{
    public DateTime? StartsAtLocal { get; set; }
    public DateTime? EndsAtLocal { get; set; }
    [Required, StringLength(ProductionService.MaxReasonLength)]
    public string Reason { get; set; } = "";
}

public sealed record ShiftSchedulePage(ShiftSchedule Schedule, bool CanLogDowntime)
{
    public static string DateInput(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string CauseName(DowntimeCause cause) => cause switch
    {
        DowntimeCause.Breakdown => "Arıza",
        DowntimeCause.Setup => "Kalıp değişimi / ayar",
        DowntimeCause.MaterialWait => "Malzeme bekleme",
        DowntimeCause.QualityCheck => "Kalite kontrolü",
        _ => "Diğer"
    };
}
