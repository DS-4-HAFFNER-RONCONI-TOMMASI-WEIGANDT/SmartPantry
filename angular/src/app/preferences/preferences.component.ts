import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { LocalizationPipe } from '@abp/ng.core';
import { ButtonComponent, ToasterService } from '@abp/ng.theme.shared';
import { finalize } from 'rxjs';
import {
  UpdateUserPreferenceDto,
  UserPreferenceDto,
  UserPreferenceService,
} from '../proxy/preferences';
import { PREFERENCE_RULES, allergenLocalizationKey, normalizeTerm } from './preference.rules';

/**
 * Estados de la pantalla. "empty" = el usuario todavía no eligió nada: se muestra
 * el formulario con los valores por defecto y un texto de ayuda.
 */
export type PreferencesViewState = 'loading' | 'error' | 'empty' | 'loaded';

/**
 * TP final - Pantalla "Mis preferencias" (RF-03 / HU-01).
 *
 * - Consume el BackEnd solo con el proxy generado (UserPreferenceService).
 * - La lista de alérgenos viene del servidor (AllergenCatalog), así no se repite acá.
 * - Las preferencias son siempre las del usuario autenticado: el servidor toma el
 *   dueño de ICurrentUser. La pantalla nunca envía un Id de usuario.
 * - Las reglas del formulario repiten las del servidor por usabilidad; el
 *   servidor vuelve a validar.
 */
@Component({
  selector: 'app-preferences',
  templateUrl: './preferences.component.html',
  styleUrl: './preferences.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LocalizationPipe, ButtonComponent],
})
export class PreferencesComponent {
  private readonly preferenceService = inject(UserPreferenceService);
  private readonly toaster = inject(ToasterService);
  private readonly fb = inject(FormBuilder);

  readonly rules = PREFERENCE_RULES;
  readonly allergenKey = allergenLocalizationKey;

  readonly state = signal<PreferencesViewState>('loading');
  readonly saving = signal(false);
  /** Tags del catálogo, en el orden en que los devuelve el servidor. */
  readonly availableAllergens = signal<string[]>([]);

  /** Últimas preferencias leídas o guardadas: "Descartar cambios" vuelve a ellas. */
  private lastSaved: UserPreferenceDto = { watchedAllergens: [], watchedIngredients: [], showAlerts: true };

  readonly form = this.fb.group({
    watchedAllergens: this.fb.control<string[]>([]),
    watchedIngredients: this.fb.control<string[]>([]),
    showAlerts: this.fb.control<boolean>(true),
  });

  /** Campo para escribir un ingrediente nuevo antes de agregarlo a la lista. */
  readonly newIngredient = this.fb.control<string>('', [
    Validators.maxLength(PREFERENCE_RULES.maxIngredientLength),
    Validators.pattern(/^[^,]*$/), // la coma separa la lista guardada en el servidor
  ]);

  constructor() {
    this.load();
  }

  // --- Carga ---------------------------------------------------------------

  /**
   * Primero pide el catálogo de alérgenos y después las preferencias propias.
   * skipHandleError: el error lo muestra la propia pantalla (estado de error con
   * "Reintentar"); sin esto, ABP además abriría su diálogo de error.
   */
  load(): void {
    this.state.set('loading');

    this.preferenceService.getAvailableAllergens({ skipHandleError: true }).subscribe({
      next: tags => {
        this.availableAllergens.set(tags ?? []);
        this.loadMine();
      },
      error: () => this.state.set('error'),
    });
  }

  private loadMine(): void {
    this.preferenceService.getMine({ skipHandleError: true }).subscribe({
      next: preference => this.show(preference),
      error: () => this.state.set('error'),
    });
  }

  private show(preference: UserPreferenceDto): void {
    this.lastSaved = {
      watchedAllergens: preference.watchedAllergens ?? [],
      watchedIngredients: preference.watchedIngredients ?? [],
      showAlerts: preference.showAlerts ?? true,
    };
    this.resetForm();

    const hasData = this.lastSaved.watchedAllergens!.length > 0 || this.lastSaved.watchedIngredients!.length > 0;
    this.state.set(hasData ? 'loaded' : 'empty');
  }

  // --- Alérgenos -------------------------------------------------------------

  isAllergenSelected(tag: string): boolean {
    return (this.form.controls.watchedAllergens.value ?? []).includes(tag);
  }

  toggleAllergen(tag: string, checked: boolean): void {
    const control = this.form.controls.watchedAllergens;
    const others = (control.value ?? []).filter(t => t !== tag);
    control.setValue(checked ? [...others, tag] : others);
    control.markAsDirty();
  }

  // --- Ingredientes ----------------------------------------------------------

  addIngredient(): void {
    const term = (this.newIngredient.value ?? '').trim();
    const list = this.form.controls.watchedIngredients;
    const current = list.value ?? [];

    if (!term || this.newIngredient.invalid) {
      this.newIngredient.markAsTouched();
      return;
    }

    if (current.some(existing => normalizeTerm(existing) === normalizeTerm(term))) {
      this.newIngredient.setErrors({ duplicate: true });
      this.newIngredient.markAsTouched();
      return;
    }

    if (current.length >= PREFERENCE_RULES.maxIngredients) {
      this.newIngredient.setErrors({ maxIngredients: true });
      this.newIngredient.markAsTouched();
      return;
    }

    list.setValue([...current, term]);
    list.markAsDirty();
    this.newIngredient.reset('');
  }

  removeIngredient(term: string): void {
    const list = this.form.controls.watchedIngredients;
    list.setValue((list.value ?? []).filter(existing => existing !== term));
    list.markAsDirty();
  }

  /** Enter en el campo agrega el ingrediente en lugar de enviar el formulario. */
  onIngredientEnter(event: Event): void {
    event.preventDefault();
    this.addIngredient();
  }

  showIngredientError(error: string): boolean {
    return this.newIngredient.hasError(error) && (this.newIngredient.dirty || this.newIngredient.touched);
  }

  // --- Guardar y descartar ---------------------------------------------------

  save(): void {
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.preferenceService
      .updateMine(this.toUpdateDto())
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: saved => {
          this.toaster.success('::Preferences:SavedSuccessfully');
          this.show(saved);
        },
        // Si el servidor rechaza los datos, el manejador de errores de ABP muestra su
        // mensaje y el formulario conserva lo que el usuario eligió.
        error: () => undefined,
      });
  }

  private toUpdateDto(): UpdateUserPreferenceDto {
    const { watchedAllergens, watchedIngredients, showAlerts } = this.form.getRawValue();
    return {
      watchedAllergens: watchedAllergens ?? [],
      watchedIngredients: watchedIngredients ?? [],
      showAlerts: showAlerts ?? true,
    };
  }

  /** Cancelación: vuelve a las últimas preferencias guardadas sin llamar al servidor. */
  discard(): void {
    this.resetForm();
  }

  private resetForm(): void {
    this.form.reset({
      watchedAllergens: [...this.lastSaved.watchedAllergens!],
      watchedIngredients: [...this.lastSaved.watchedIngredients!],
      showAlerts: this.lastSaved.showAlerts!,
    });
    this.newIngredient.reset('');
  }
}
