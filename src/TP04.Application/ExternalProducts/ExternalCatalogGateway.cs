using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-1, RF-05 / RF-07 / RF-09 / HU-05): punto único de acceso a la consulta
/// por código de barras del catálogo externo.
///
/// Junta en un solo lugar lo que antes hacía el AppService con el cliente:
///   1. llama a <see cref="IExternalProductCatalogClient"/> (interfaz propia; la
///      implementación HTTP vive en HttpApi.Host);
///   2. traduce las fallas del proveedor a estados (nunca un error 500);
///   3. normaliza los datos: recorta espacios y deja en null lo inválido o vacío
///      (RF-09: no se inventan valores);
///   4. mide la llamada y la registra con <see cref="IExternalCallRecorder"/>
///      (regla de negocio 5: sin código buscado ni datos del usuario).
///
/// Nombre acordado con el grupo: el Frente 2 la reutiliza para guardar productos
/// (RF-08), así la medición y el manejo de fallas no se repiten. Los métodos son
/// virtual para que se pueda simular con NSubstitute en las pruebas de otros frentes.
/// ABP la registra sola por ser ITransientDependency.
/// </summary>
public class ExternalCatalogGateway : ITransientDependency
{
    private const string ValidNutriScores = "abcde";
    private const int MinNovaGroup = 1;
    private const int MaxNovaGroup = 4;

    private readonly IExternalProductCatalogClient _catalogClient;
    private readonly IExternalCallRecorder _callRecorder;

    public ExternalCatalogGateway(
        IExternalProductCatalogClient catalogClient,
        IExternalCallRecorder callRecorder)
    {
        _catalogClient = catalogClient;
        _callRecorder = callRecorder;
    }

    /// <summary>
    /// Consulta un producto por código. Siempre devuelve un resultado con estado; solo
    /// deja pasar errores inesperados (por ejemplo, un bug), que no son fallas del proveedor.
    /// </summary>
    public virtual async Task<ExternalCatalogLookup> GetByBarcodeAsync(string barcode)
    {
        // Se mide con DateTime.UtcNow antes y después (resta simple, visto en la materia).
        var startedAt = DateTime.UtcNow;
        ExternalCatalogLookup lookup;

        try
        {
            var external = await _catalogClient.GetByBarcodeAsync(barcode);

            lookup = external is null
                ? new ExternalCatalogLookup(ExternalProductLookupStatus.NotFound)
                : new ExternalCatalogLookup(ExternalProductLookupStatus.Found, Normalize(external, barcode));
        }
        catch (ExternalCatalogRateLimitException)
        {
            lookup = new ExternalCatalogLookup(ExternalProductLookupStatus.RateLimited);
        }
        catch (ExternalCatalogUnavailableException)
        {
            lookup = new ExternalCatalogLookup(ExternalProductLookupStatus.Unavailable);
        }

        await RecordSafelyAsync(ExternalCallOperation.BarcodeLookup, lookup.Status, startedAt);

        return lookup;
    }

    /// <summary>
    /// Registra la llamada sin que un fallo del registro rompa la consulta del usuario
    /// (la interfaz pide no lanzar, pero igual nos protegemos por si una implementación falla).
    /// </summary>
    private async Task RecordSafelyAsync(
        ExternalCallOperation operation,
        ExternalProductLookupStatus status,
        DateTime startedAt)
    {
        try
        {
            await _callRecorder.RecordAsync(new ExternalCallRecord
            {
                Operation = operation,
                Outcome = ToOutcome(status),
                DurationMs = (long)(DateTime.UtcNow - startedAt).TotalMilliseconds,
                OccurredAt = startedAt
            });
        }
        catch (Exception)
        {
            // Las métricas nunca rompen la consulta: se pierde este registro y se sigue.
        }
    }

    /// <summary>Traduce el estado de la consulta al resultado que se guarda en las métricas.</summary>
    internal static ExternalCallOutcome ToOutcome(ExternalProductLookupStatus status)
    {
        return status switch
        {
            ExternalProductLookupStatus.Found => ExternalCallOutcome.Success,
            ExternalProductLookupStatus.NotFound => ExternalCallOutcome.NotFound,
            ExternalProductLookupStatus.RateLimited => ExternalCallOutcome.RateLimited,
            _ => ExternalCallOutcome.Unavailable
        };
    }

    // -------------------------------------------------------------------------
    // Normalización (RF-07 / RF-09): un dato vacío o inválido queda en null.
    // -------------------------------------------------------------------------

    private static ExternalProductDto Normalize(ExternalProductDto external, string requestedBarcode)
    {
        var ingredients = NullIfBlank(external.IngredientsText);

        return new ExternalProductDto
        {
            Barcode = NullIfBlank(external.Barcode) ?? requestedBarcode,
            Name = NullIfBlank(external.Name),
            Brand = NullIfBlank(external.Brand),
            ImageUrl = NullIfBlank(external.ImageUrl),
            Categories = CleanList(external.Categories),
            IngredientsText = ingredients,
            AllergenTags = NormalizeAllergens(external.AllergenTags, ingredients),
            NutriScore = NormalizeNutriScore(external.NutriScore),
            NovaGroup = external.NovaGroup is >= MinNovaGroup and <= MaxNovaGroup ? external.NovaGroup : null
        };
    }

    /// <summary>
    /// Criterio de alérgenos (lo usa el Frente 3 para decidir "no verificable"):
    ///  - lista con tags → se devuelve tal cual (recortada);
    ///  - lista vacía y el producto TIENE ingredientes → lista vacía: Open Food Facts
    ///    calcula los alérgenos a partir de los ingredientes, así que "vacía" significa
    ///    "no se detectaron alérgenos";
    ///  - lista vacía SIN ingredientes, o lista ausente → null ("no informado").
    /// </summary>
    private static List<string>? NormalizeAllergens(List<string>? tags, string? ingredients)
    {
        if (tags is null)
        {
            return null;
        }

        var cleaned = CleanList(tags);

        if (cleaned is not null)
        {
            return cleaned;
        }

        return ingredients is null ? null : new List<string>();
    }

    /// <summary>Nutri-Score válido: una sola letra de "a" a "e". "unknown", "not-applicable", etc. → null.</summary>
    internal static string? NormalizeNutriScore(string? value)
    {
        var grade = NullIfBlank(value)?.ToLowerInvariant();

        return grade is { Length: 1 } && ValidNutriScores.Contains(grade[0]) ? grade : null;
    }

    /// <summary>Recorta cada elemento y quita los vacíos. Si no queda ninguno → null.</summary>
    private static List<string>? CleanList(List<string>? values)
    {
        var cleaned = values?
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim())
            .ToList();

        return cleaned is { Count: > 0 } ? cleaned : null;
    }

    internal static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
