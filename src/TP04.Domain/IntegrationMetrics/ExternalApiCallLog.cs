using System;
using TP04.ExternalProducts;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: registro persistido de UNA llamada al catálogo externo (Open Food Facts),
/// usado para las métricas del administrador.
///
/// Regla de negocio 5: solo guarda qué operación se hizo, cómo terminó, cuánto tardó y
/// cuándo. A propósito NO tiene usuario, código de barras, texto buscado ni respuesta.
/// Por eso hereda de Entity y no de una clase auditada: las auditadas guardan
/// CreatorId, que es el usuario que hizo la búsqueda.
/// </summary>
public class ExternalApiCallLog : Entity<Guid>
{
    public virtual ExternalCallOperation Operation { get; private set; }

    public virtual ExternalCallOutcome Outcome { get; private set; }

    /// <summary>Duración de la llamada en milisegundos (0 o más).</summary>
    public virtual long DurationMs { get; private set; }

    /// <summary>Momento de la llamada, en UTC.</summary>
    public virtual DateTime OccurredAt { get; private set; }

    // Requerido por EF Core.
    protected ExternalApiCallLog() { }

    public ExternalApiCallLog(
        Guid id,
        ExternalCallOperation operation,
        ExternalCallOutcome outcome,
        long durationMs,
        DateTime occurredAt
    ) : base(id)
    {
        // Se valida todo antes de asignar: no queda un registro a medio armar.
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "Operación externa desconocida.");
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Resultado de llamada externa desconocido.");
        }

        Check.Range(durationMs, nameof(durationMs), 0, long.MaxValue);

        Operation = operation;
        Outcome = outcome;
        DurationMs = durationMs;
        OccurredAt = occurredAt;
    }
}
