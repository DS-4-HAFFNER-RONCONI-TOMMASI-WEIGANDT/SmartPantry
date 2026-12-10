using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3, RF-06): entrada de la búsqueda por texto en el catálogo externo.
    ///
    /// Hereda de PagedResultRequestDto: SkipCount (cuántos resultados saltear) y
    /// MaxResultCount (tamaño de página), que es lo que manda el ListService de Angular.
    /// El texto es el dato de búsqueda, no un dato del usuario.
    /// </summary>
    public class ExternalProductTextSearchDto : PagedResultRequestDto
    {
        [Required(ErrorMessage = "El texto de búsqueda es obligatorio.")]
        [StringLength(
            ExternalProductConsts.MaxSearchTextLength,
            ErrorMessage = "El texto de búsqueda admite hasta 100 caracteres.")]
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// Tamaño de página: de 1 a 50 (el valor por defecto de ABP permite hasta 1000).
        /// </summary>
        [Required]
        [Range(
            1,
            ExternalProductConsts.MaxSearchPageSize,
            ErrorMessage = "Se pueden pedir entre 1 y 50 resultados por página.")]
        public override int MaxResultCount { get; set; } = ExternalProductConsts.DefaultSearchPageSize;

        /// <summary>
        /// El mínimo de 2 caracteres se controla sin contar los espacios de los extremos:
        /// "  a  " no es una búsqueda válida aunque tenga 5 caracteres.
        /// </summary>
        public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var result in base.Validate(validationContext))
            {
                yield return result;
            }

            if ((Text?.Trim().Length ?? 0) < ExternalProductConsts.MinSearchTextLength)
            {
                yield return new ValidationResult(
                    "El texto de búsqueda debe tener al menos 2 caracteres.",
                    new[] { nameof(Text) });
            }
        }
    }
}
