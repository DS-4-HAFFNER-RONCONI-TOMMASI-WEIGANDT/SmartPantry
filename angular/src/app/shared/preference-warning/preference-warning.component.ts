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
 *
 * Modo compacto (compact = true), para listas como Mi despensa:
 * - solo Match y NotVerifiable, en una línea chica y sin recuadro;
 * - NoMatch no se muestra porque no es una alerta (y nunca significa "seguro"), y
 *   NoPreferences tampoco: la lista avisa una sola vez arriba;
 * - sin el aviso de diagnóstico: la lista lo muestra una sola vez.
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

  /** true = una línea por fila, solo Match y NotVerifiable, sin el aviso de diagnóstico. */
  readonly compact = input(false);

  readonly status = PreferenceCheckStatus;

  /** Estado a mostrar, o null si no corresponde mostrar la advertencia. */
  readonly visibleStatus = computed<PreferenceCheckStatus | null>(() => {
    const warning = this.warning();
    if (!warning || warning.showAlerts === false || warning.status === undefined || warning.status === null) {
      return null;
    }
    if (this.compact() && warning.status !== PreferenceCheckStatus.Match
      && warning.status !== PreferenceCheckStatus.NotVerifiable) {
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

  /** Clases de Bootstrap del contenedor según el modo y el estado: solo Match se destaca. */
  readonly containerClass = computed(() => {
    const status = this.visibleStatus();

    if (this.compact()) {
      // Una línea de texto, sin recuadro, para no cargar cada fila de la lista.
      const color = status === PreferenceCheckStatus.Match ? 'text-warning-emphasis' : 'text-muted';
      return `small text-break ${color}`;
    }

    switch (status) {
      case PreferenceCheckStatus.Match:
        return 'alert alert-warning small py-2 px-3 mb-0';
      case PreferenceCheckStatus.NotVerifiable:
        return 'alert alert-secondary small py-2 px-3 mb-0';
      case PreferenceCheckStatus.NoPreferences:
        return 'alert alert-info small py-2 px-3 mb-0';
      default:
        return 'alert alert-light border small py-2 px-3 mb-0';
    }
  });
}
