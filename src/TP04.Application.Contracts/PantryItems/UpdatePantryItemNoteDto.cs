using System.ComponentModel.DataAnnotations;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-14: nota privada de un ítem de la despensa. Vacía o con solo espacios borra
    /// la nota. El largo se valida en el servidor; la interfaz repite el límite.
    /// </summary>
    public class UpdatePantryItemNoteDto
    {
        [StringLength(PantryItemConsts.MaxNoteLength)]
        public string? Note { get; set; }
    }
}
