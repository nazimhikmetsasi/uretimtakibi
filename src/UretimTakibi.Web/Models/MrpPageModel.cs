using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Models;

public sealed record MrpPageModel(DateOnly? Through, MrpResult? Plan, string? Error);

public sealed record MaterialSettingsPageModel(IReadOnlyList<MaterialPlanningSettings> Materials,
    MaterialPlanningSettings? Selected, MaterialSettingsForm? Form);

public sealed class MaterialSettingsForm
{
    [ModelBinder(BinderType = typeof(InvariantDecimalModelBinder))]
    public decimal? MinimumPurchaseQuantity { get; set; }
    public int? ProcurementLeadDays { get; set; }
}

public static class MrpPresentation
{
    public static string UnitLabel(ProductUnit unit) => unit switch
    {
        ProductUnit.Piece => "Adet",
        ProductUnit.Kg => "kg",
        ProductUnit.Meter => "m",
        _ => "—"
    };
}
