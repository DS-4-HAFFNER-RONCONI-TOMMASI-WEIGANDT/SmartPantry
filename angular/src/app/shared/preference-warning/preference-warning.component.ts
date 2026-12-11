import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { PreferenceCheckStatus, PreferenceWarningDto } from '../../proxy/preferences';
import { AllergenLabel, toAllergenLabel } from '../../products/product-labels';

/**
 * TP final - Advertencia por preferencias (RF-12 / HU-04), reutilizable.
 *
 * Muestra la PreferenceWarningDto que calcula el servidor. La pantalla no decide
 * nada: solo elige el texto según el estado.
 * - Match: "Contiene: …" con los alérgenos (texto localizado) y los términos
 *   vigilados tal como los escribió el usuario.
 * - NotVerifiable: faltan datos (regla de negocio 2). Nunca se muestra como "sin coincidencias".
 * - NoMatch: "Sin coincidencias en los datos disponibles", no "seguro".
 * - NoPreferences: enlace a Mis preferencias.
 * - Siempre con el aviso de que no es un diagnóstico (regla de negocio 1).
 * - No muestra nada si no hay advertencia o si el usuario apagó las alertas (ShowAlerts).
 */
@Component({
  selector: 'app-preference-warning',
  templateUrl: './preference-warning.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, LocalizationPipe],
})
export class PreferenceWarningComponent {
  /** La advertencia del DTO (preferenceWarning). null o undefined = no hay nada que mostrar. */
  readonly warning = input<PreferenceWarningDto | null | undefined>(null);

  readonly status = PreferenceCheckStatus;

  /** Estado a mostrar, o null si no corresponde mostrar la advertencia. */
  readonly visibleStatus = computed<PreferenceCheckStatus | null>(() => {
    const warning = this.warning();
    if (!warning || warning.showAlerts === false || warning.status === undefined || warning.status === null) {
      return null;
    }
    return warning.status;
  });

  /** Lo encontrado: primero los alérgenos (localizados) y después los términos vigilados. */
  readonly matches = computed<AllergenLabel[]>(() => {
    const warning = this.warning();
    const allergens = (warning?.matchedAllergens ?? []).map(tag => toAllergenLabel(tag));
    const ingredients = (warning?.matchedIngredients ?? []).map(term => ({
      tag: term,
      localizationKey: null,
      text: term,
    }));
    return [...allergens, ...ingredients];
  });

  /** Color de Bootstrap según el estado: solo Match se destaca como alerta. */
  readonly cssClass = computed(() => {
    switch (this.visibleStatus()) {
      case PreferenceCheckStatus.Match:
        return 'alert-warning';
      case PreferenceCheckStatus.NotVerifiable:
        return 'alert-secondary';
      case PreferenceCheckStatus.NoPreferences:
        return 'alert-info';
      default:
        return 'alert-light border';
    }
  });
}
