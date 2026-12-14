/**
 * Reglas de las preferencias alimentarias (RF-03).
 *
 * Repiten las del servidor (UserPreferenceConsts / UserPreference) solo por
 * usabilidad: el BackEnd vuelve a validar y es quien decide.
 */
export const PREFERENCE_RULES = {
  maxIngredients: 20,
  maxIngredientLength: 50,
} as const;

/**
 * Forma normalizada para detectar ingredientes repetidos, igual que
 * PreferenceTextNormalizer en el servidor: sin mayúsculas ni acentos
 * ("Maní" = "mani"). La "ñ" se conserva porque es otra letra.
 */
export function normalizeTerm(text: string): string {
  return text
    .trim()
    .toLowerCase()
    .replace(/[áàâä]/g, 'a')
    .replace(/[éèêë]/g, 'e')
    .replace(/[íìîï]/g, 'i')
    .replace(/[óòôö]/g, 'o')
    .replace(/[úùûü]/g, 'u')
    .replace(/ç/g, 'c');
}

/** Clave de localización de un alérgeno: "en:milk" -> "::Allergen:milk" (AllergenCatalog). */
export function allergenLocalizationKey(tag: string): string {
  return '::Allergen:' + tag.replace(/^en:/, '');
}
