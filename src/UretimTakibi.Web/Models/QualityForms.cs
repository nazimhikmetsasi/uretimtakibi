using System.ComponentModel.DataAnnotations;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Models;

public class QualityReasonForm
{
    [Required, StringLength(ProductionService.MaxReasonLength)]
    public string Reason { get; set; } = "";
}

public sealed class QualityDecisionForm : QualityReasonForm
{
    [Required]
    public QualityDisposition? Decision { get; set; }
}

public static class QualityLabels
{
    public static string Display(QualityDisposition? decision) => decision switch
    {
        QualityDisposition.Quarantined => "Karantinada",
        QualityDisposition.Cleared => "Serbest bırakıldı",
        _ => "İnceleme bekliyor"
    };
}
