using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TP04.Localization;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: rango de fechas (UTC) del resumen de métricas. Los dos son opcionales:
/// sin "hasta" se usa el momento actual y sin "desde", los últimos
/// IntegrationMetricsConsts.DefaultRangeDays días antes de "hasta".
///
/// La validación se hace en el servidor (mismo patrón que PantryItemDetailsDto):
/// "desde" no puede ser posterior a "hasta" y el rango no puede superar
/// IntegrationMetricsConsts.MaxRangeDays días. ABP la convierte en un 400.
/// </summary>
public class GetIntegrationMetricsInput : IValidatableObject
{
    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Solo hay algo que validar si se indica "desde": el rango por defecto
        // (7 días antes de "hasta") siempre es válido.
        if (!From.HasValue)
        {
            yield break;
        }

        var localizer = validationContext.GetRequiredService<IStringLocalizer<TP04Resource>>();
        var to = To ?? DateTime.UtcNow;

        if (From.Value > to)
        {
            yield return new ValidationResult(
                localizer["IntegrationMetrics:Validation:FromAfterTo"],
                new[] { nameof(From), nameof(To) });
        }
        else if (to - From.Value > TimeSpan.FromDays(IntegrationMetricsConsts.MaxRangeDays))
        {
            yield return new ValidationResult(
                localizer["IntegrationMetrics:Validation:RangeTooLong", IntegrationMetricsConsts.MaxRangeDays],
                new[] { nameof(From), nameof(To) });
        }
    }
}
