using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace UretimTakibi.Web.Models;

public sealed class InvariantDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value = context.ValueProvider.GetValue(context.ModelName);
        if (value == ValueProviderResult.None)
            return Task.CompletedTask;

        context.ModelState.SetModelValue(context.ModelName, value);
        if (string.IsNullOrWhiteSpace(value.FirstValue) && Nullable.GetUnderlyingType(context.ModelType) == typeof(decimal))
            context.Result = ModelBindingResult.Success(null);
        else if (decimal.TryParse(value.FirstValue, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number))
            context.Result = ModelBindingResult.Success(number);
        else
            context.ModelState.TryAddModelError(context.ModelName, "Geçerli bir sayı girin.");

        return Task.CompletedTask;
    }
}
