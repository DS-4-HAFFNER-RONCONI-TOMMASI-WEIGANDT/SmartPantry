using System.ComponentModel.DataAnnotations;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-02): datos para cambiar o quitar la foto de perfil del usuario
    /// actual. No recibe UserId: el dueño lo decide el servidor (ICurrentUser).
    ///
    /// Aquí solo se limita el largo para cortar pedidos enormes. Que sea una URL
    /// http o https lo valida la entidad UserPreference, que es la dueña de la regla.
    /// </summary>
    public class UpdateProfilePhotoDto
    {
        /// <summary>URL de la imagen. Vacía o null = quitar la foto.</summary>
        [StringLength(UserPreferenceConsts.MaxProfilePhotoUrlLength)]
        public string? PhotoUrl { get; set; }
    }
}
