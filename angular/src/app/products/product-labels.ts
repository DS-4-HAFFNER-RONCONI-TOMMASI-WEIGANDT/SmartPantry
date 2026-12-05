/**
 * TP final (F1-2 / F1-4): ayudas para mostrar datos de productos de Open Food Facts.
 *
 * Es la misma lista de 14 alérgenos que AllergenCatalog (Domain.Shared). Los textos
 * están en es.json / en.json con la clave "Allergen:<tag sin en:>" (por ejemplo
 * "Allergen:milk"), así que acá solo se arma la clave; no se duplican textos.
 */
export const KNOWN_ALLERGEN_TAGS: readonly string[] = [
  'en:gluten',
  'en:crustaceans',
  'en:eggs',
  'en:fish',
  'en:peanuts',
  'en:soybeans',
  'en:milk',
  'en:nuts',
  'en:celery',
  'en:mustard',
  'en:sesame-seeds',
  'en:sulphur-dioxide-and-sulphites',
  'en:lupin',
  'en:molluscs',
];

/** Un alérgeno listo para mostrar: clave de localización (si es conocido) o texto legible. */
export interface AllergenLabel {
  tag: string;
  localizationKey: string | null;
  text: string;
}

/**
 * Conocido ("en:milk") → clave "::Allergen:milk".
 * Desconocido ("en:kiwi-fruit" o "fr:noix") → texto legible sin prefijo: "kiwi fruit".
 */
export function toAllergenLabel(tag: string): AllergenLabel {
  const normalized = (tag ?? '').trim().toLowerCase();

  if (KNOWN_ALLERGEN_TAGS.includes(normalized)) {
    return {
      tag: normalized,
      localizationKey: `::Allergen:${normalized.substring(3)}`,
      text: normalized.substring(3),
    };
  }

  return { tag: normalized, localizationKey: null, text: readableTag(normalized) };
}

/** Quita el prefijo de idioma ("en:", "fr:") y cambia guiones por espacios. */
export function readableTag(tag: string): string {
  const withoutPrefix = tag.includes(':') ? tag.substring(tag.indexOf(':') + 1) : tag;
  return withoutPrefix.replace(/-/g, ' ').trim();
}

/** Nutri-Score válido ("a" a "e") en minúscula, o null si no se puede mostrar. */
export function validNutriScore(value: string | null | undefined): string | null {
  const grade = (value ?? '').trim().toLowerCase();
  return /^[a-e]$/.test(grade) ? grade : null;
}

/** Grupo NOVA válido (1 a 4), o null. */
export function validNovaGroup(value: number | null | undefined): number | null {
  return value !== null && value !== undefined && Number.isInteger(value) && value >= 1 && value <= 4
    ? value
    : null;
}
