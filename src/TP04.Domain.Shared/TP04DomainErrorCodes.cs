namespace TP04;

public static class TP04DomainErrorCodes
{
    /* You can add your business exception error codes here, as constants */

    public const string ProductDuplicateBarcode = "TP04:Product:DuplicateBarcode";

    // TP final (RF-08): un producto que está en alguna despensa no se puede borrar.
    public const string ProductInUse = "TP04:Product:InUse";

    // TP10 (RF-11): reglas del ítem de despensa.
    public const string PantryItemNegativeQuantity = "TP04:PantryItem:NegativeQuantity";
    public const string PantryItemAlreadyConsumed = "TP04:PantryItem:AlreadyConsumed";

    // TP final (RF-03): reglas de las preferencias alimentarias.
    public const string UserPreferenceUnknownAllergen = "TP04:UserPreference:UnknownAllergen";
    public const string UserPreferenceTooManyIngredients = "TP04:UserPreference:TooManyIngredients";
    public const string UserPreferenceIngredientTooLong = "TP04:UserPreference:IngredientTooLong";
    public const string UserPreferenceInvalidIngredient = "TP04:UserPreference:InvalidIngredient";

    // TP final (RF-02): foto de perfil por URL.
    public const string UserPreferenceInvalidProfilePhotoUrl = "TP04:UserPreference:InvalidProfilePhotoUrl";
    public const string UserPreferenceProfilePhotoUrlTooLong = "TP04:UserPreference:ProfilePhotoUrlTooLong";
}
