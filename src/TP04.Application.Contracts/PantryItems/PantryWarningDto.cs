using System;
using Volo.Abp.Application.Dtos;

namespace TP04.PantryItems
{
    /// <summary>
    /// HU-04 / RF-15: advertencia activa sobre un ítem de la despensa del usuario
    /// autenticado, con el nombre del producto para mostrarla en "Mi despensa".
    /// El propietario no se expone: siempre es el usuario actual.
    /// </summary>
    public class PantryWarningDto : EntityDto<Guid>
    {
        public Guid PantryItemId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public PantryWarningType Type { get; set; }

        /// <summary>Fecha calendario sin hora; en JSON viaja como "yyyy-MM-dd".</summary>
        public DateOnly ExpirationDate { get; set; }

        /// <summary>true si ya venció; false si está por vencer.</summary>
        public bool IsExpired { get; set; }
    }
}
