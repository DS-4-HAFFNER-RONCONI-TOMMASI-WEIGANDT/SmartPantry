namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-02): foto de perfil del usuario actual. Se devuelve un objeto y no
    /// un string suelto para que "sin foto" viaje como { photoUrl: null } (JSON) en
    /// lugar de una respuesta vacía.
    /// </summary>
    public class ProfilePhotoDto
    {
        /// <summary>URL http o https de la imagen; null = sin foto.</summary>
        public string? PhotoUrl { get; set; }
    }
}
