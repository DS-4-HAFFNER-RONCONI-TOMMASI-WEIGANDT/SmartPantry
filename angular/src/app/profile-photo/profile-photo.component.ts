import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { ButtonComponent, ToasterService } from '@abp/ng.theme.shared';
import { finalize } from 'rxjs';
import { ProfilePhotoDto, UserPreferenceService } from '../proxy/preferences';

/**
 * Reglas del campo. Repiten las del servidor (UserPreferenceConsts y
 * UserPreference.SetProfilePhotoUrl) solo por usabilidad: el BackEnd vuelve a validar.
 */
export const PROFILE_PHOTO_RULES = {
  maxUrlLength: 500,
  /** Dirección http o https sin espacios. El servidor la valida con Uri.TryCreate. */
  urlPattern: /^https?:\/\/\S+$/i,
} as const;

/** Estados de la pantalla. "empty" = el usuario no tiene foto; "loaded" = tiene una. */
export type ProfilePhotoViewState = 'loading' | 'error' | 'empty' | 'loaded';

/**
 * TP final - Pantalla "Mi foto de perfil" (RF-02).
 *
 * - Por decisión del grupo la foto es la URL de una imagen: no se suben archivos.
 * - Consume el BackEnd solo con el proxy generado (UserPreferenceService). La foto es
 *   siempre la del usuario autenticado: el servidor toma el dueño de ICurrentUser.
 * - El nombre visible y el correo se cambian en la pantalla de cuenta de ABP
 *   (/account/manage); acá solo se enlaza, no se duplica.
 * - Si la imagen no carga (dirección rota o servidor caído) se muestra un ícono genérico.
 */
@Component({
  selector: 'app-profile-photo',
  templateUrl: './profile-photo.component.html',
  styleUrl: './profile-photo.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, LocalizationPipe, ButtonComponent],
})
export class ProfilePhotoComponent {
  private readonly preferenceService = inject(UserPreferenceService);
  private readonly toaster = inject(ToasterService);
  private readonly fb = inject(FormBuilder);

  readonly rules = PROFILE_PHOTO_RULES;

  readonly state = signal<ProfilePhotoViewState>('loading');
  readonly saving = signal(false);
  /** Foto guardada en el servidor; null = sin foto. */
  readonly savedUrl = signal<string | null>(null);
  /** Última dirección cuya imagen no cargó: para esa se muestra el ícono genérico. */
  readonly failedUrl = signal<string | null>(null);

  readonly form = this.fb.group({
    photoUrl: this.fb.control<string>('', [
      Validators.maxLength(PROFILE_PHOTO_RULES.maxUrlLength),
      Validators.pattern(PROFILE_PHOTO_RULES.urlPattern),
    ]),
  });

  /** Atajo al único campo del formulario. */
  readonly photoUrl = this.form.controls.photoUrl;

  constructor() {
    this.load();
  }

  // --- Carga ---------------------------------------------------------------

  /**
   * skipHandleError: el error lo muestra la propia pantalla (estado de error con
   * "Reintentar"); sin esto, ABP además abriría su diálogo de error.
   */
  load(): void {
    this.state.set('loading');

    this.preferenceService.getMyPhoto({ skipHandleError: true }).subscribe({
      next: photo => this.show(photo),
      error: () => this.state.set('error'),
    });
  }

  private show(photo: ProfilePhotoDto): void {
    const url = photo.photoUrl ?? null;
    this.savedUrl.set(url);
    this.photoUrl.reset(url ?? '');
    this.state.set(url ? 'loaded' : 'empty');
  }

  // --- Vista previa ----------------------------------------------------------

  /** Lo escrito, si es una dirección válida; si no, la foto guardada. */
  previewUrl(): string | null {
    const typed = (this.photoUrl.value ?? '').trim();
    return typed && this.photoUrl.valid ? typed : this.savedUrl();
  }

  onImageError(url: string): void {
    this.failedUrl.set(url);
  }

  showError(error: string): boolean {
    return this.photoUrl.hasError(error) && (this.photoUrl.dirty || this.photoUrl.touched);
  }

  // --- Guardar, quitar y descartar -------------------------------------------

  save(): void {
    if (this.saving() || this.photoUrl.invalid) {
      this.photoUrl.markAsTouched();
      return;
    }

    // Un campo vacío quita la foto: el servidor lo trata igual que "Quitar foto".
    const url = (this.photoUrl.value ?? '').trim();
    this.send(url || null, url ? '::ProfilePhoto:SavedSuccessfully' : '::ProfilePhoto:RemovedSuccessfully');
  }

  remove(): void {
    if (this.saving()) {
      return;
    }

    this.send(null, '::ProfilePhoto:RemovedSuccessfully');
  }

  /** Cancelación: vuelve a la foto guardada sin llamar al servidor. */
  discard(): void {
    this.photoUrl.reset(this.savedUrl() ?? '');
  }

  private send(photoUrl: string | null, successMessage: string): void {
    this.saving.set(true);
    this.preferenceService
      .updateMyPhoto({ photoUrl })
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: saved => {
          this.toaster.success(successMessage);
          this.show(saved);
        },
        // Si el servidor rechaza la dirección, el manejador de errores de ABP muestra
        // su mensaje y el campo conserva lo que el usuario escribió.
        error: () => undefined,
      });
  }
}
