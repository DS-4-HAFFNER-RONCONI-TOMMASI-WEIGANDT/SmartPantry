import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ABP, ListService, LocalizationPipe, PagedResultDto } from '@abp/ng.core';
import {
  ButtonComponent,
  Confirmation,
  ConfirmationService,
  ModalCloseDirective,
  ModalComponent,
  ToasterService,
} from '@abp/ng.theme.shared';
import { NgbPagination } from '@ng-bootstrap/ng-bootstrap';
import { EMPTY, Observable, catchError, finalize, tap } from 'rxjs';
import {
  PantryItemDto,
  PantryItemExpirationState,
  PantryItemService,
  PantryItemStatus,
  PantryWarningDto,
  PantryWarningService,
  UpdatePantryItemDto,
} from '../proxy/pantry-items';
import { PreferenceCheckStatus, PreferenceWarningDto } from '../proxy/preferences';
import { PreferenceWarningComponent } from '../shared/preference-warning/preference-warning.component';
import { PANTRY_ITEM_RULES, expirationDateValidator } from './pantry-item.validators';

/** ¿La fila muestra una alerta (modo compacto)? Solo Match y NotVerifiable, si el usuario quiere verlas. */
function isRowAlert(warning: PreferenceWarningDto | null | undefined): boolean {
  return (
    warning?.showAlerts === true &&
    (warning.status === PreferenceCheckStatus.Match || warning.status === PreferenceCheckStatus.NotVerifiable)
  );
}

/** Estados de la pantalla: carga, error, lista vacía y resultados. */
export type PantryViewState = 'loading' | 'error' | 'empty' | 'loaded';

/** Qué ítems se muestran. Los consumidos se conservan como historial (regla 6). */
export type PantryFilter = 'active' | 'consumed' | 'all';

/** Página que se muestra (totalCount siempre definido). */
export interface PantryPage {
  items: PantryItemDto[];
  totalCount: number;
}

/**
 * TP10 - Pantalla "Mi despensa" (RF-11, con RF-09 para los datos faltantes).
 *
 * - Consume el BackEnd sólo con el proxy generado (PantryItemService). No hay tipos
 *   ni llamadas HttpClient propias para la despensa.
 * - El listado es paginado en el servidor, por eso se usa ListService.
 * - Que cada usuario vea y modifique sólo sus ítems lo garantiza el servidor
 *   (ICurrentUser + 404 para ítems ajenos). Ocultar botones no es seguridad.
 * - RF-14: cada ítem (también el consumido) puede tener una nota privada, que se edita en
 *   un modal propio y se guarda con el proxy generado (updateNote). Solo la ve su dueño:
 *   lo garantiza el servidor, no la interfaz.
 * - RF-13 / HU-04: cada ítem muestra una insignia "Por vencer" o "Vencido" (estado que
 *   calcula el servidor con la regla del worker) y, arriba de la lista, un panel con las
 *   advertencias activas que generó el worker (RF-15).
 * - RF-12 / HU-04: cada ítem muestra su advertencia por preferencias en modo compacto
 *   (solo "Contiene: …" o "No se puede verificar", en una línea). NoMatch no se muestra
 *   en la fila porque no es una alerta (y nunca significa "seguro"). Arriba de la lista,
 *   una sola vez: el aviso de que no es un diagnóstico (si alguna fila muestra una
 *   alerta) y, si el usuario no tiene preferencias, el enlace a Mis preferencias.
 *   Todo sale de los ítems que devuelve el servidor: no hay llamadas extra.
 */
@Component({
  selector: 'app-pantry',
  templateUrl: './pantry.component.html',
  styleUrl: './pantry.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    DatePipe,
    DecimalPipe,
    LocalizationPipe,
    ModalComponent,
    ModalCloseDirective,
    ButtonComponent,
    NgbPagination,
    RouterLink,
    PreferenceWarningComponent,
  ],
  providers: [ListService],
})
export class PantryComponent {
  readonly list = inject(ListService);
  private readonly pantryItemService = inject(PantryItemService);
  private readonly pantryWarningService = inject(PantryWarningService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly toaster = inject(ToasterService);
  private readonly fb = inject(FormBuilder);

  readonly status = PantryItemStatus;
  readonly expirationState = PantryItemExpirationState;
  readonly rules = PANTRY_ITEM_RULES;

  // --- Listado -------------------------------------------------------------
  readonly state = signal<PantryViewState>('loading');
  readonly result = signal<PantryPage>({ items: [], totalCount: 0 });
  readonly filter = signal<PantryFilter>('active');
  /** Ítem con una acción (consumir / eliminar) en curso, para deshabilitar sus botones. */
  readonly busyItemId = signal<string | null>(null);

  // --- Advertencias (RF-15) ---------------------------------------------------
  /** Advertencias activas del usuario. Vacío si no hay o si no se pudieron cargar. */
  readonly warnings = signal<PantryWarningDto[]>([]);

  // --- Advertencias por preferencias (RF-12) ------------------------------------
  /** true si alguna fila de la página muestra una alerta: el aviso de diagnóstico va una vez arriba. */
  readonly hasVisiblePreferenceWarning = computed(() =>
    this.result().items.some(item => isRowAlert(item.preferenceWarning)),
  );

  /** true si el usuario no tiene preferencias (y no apagó las alertas): enlace a Mis preferencias. */
  readonly hasNoPreferences = computed(() =>
    this.result().items.some(
      item =>
        item.preferenceWarning?.showAlerts === true &&
        item.preferenceWarning.status === PreferenceCheckStatus.NoPreferences,
    ),
  );

  // --- Nota privada (RF-14) --------------------------------------------------
  readonly isNoteModalOpen = signal(false);
  readonly savingNote = signal(false);
  readonly noteItem = signal<PantryItemDto | null>(null);

  readonly noteForm = this.fb.group({
    note: this.fb.control<string>('', [Validators.maxLength(PANTRY_ITEM_RULES.maxNoteLength)]),
  });

  // --- Edición ---------------------------------------------------------------
  readonly isModalOpen = signal(false);
  readonly saving = signal(false);
  readonly selectedItem = signal<PantryItemDto | null>(null);
  private dateBadInput = false;

  readonly form = this.fb.group({
    quantity: this.fb.control<number | null>(null, [
      Validators.min(0),
      Validators.max(PANTRY_ITEM_RULES.maxQuantity),
    ]),
    unit: this.fb.control<string>('', [Validators.maxLength(PANTRY_ITEM_RULES.maxUnitLength)]),
    expirationDate: this.fb.control<string>('', [
      expirationDateValidator(() => this.dateBadInput),
    ]),
  });

  constructor() {
    // ListService arma la consulta (página, tamaño, orden) y vuelve a pedir la lista
    // cada vez que se llama a list.get() o cambia la página.
    this.list
      .hookToQuery(query => this.loadPage(query))
      .pipe(takeUntilDestroyed())
      .subscribe();

    this.loadWarnings();
  }

  // --- Listado -------------------------------------------------------------

  changeFilter(value: string): void {
    this.filter.set(value as PantryFilter);
    this.list.page = 0;
    this.list.get();
  }

  onPageChange(page: number): void {
    this.list.page = page - 1; // ngb-pagination empieza en 1, ListService en 0
  }

  retry(): void {
    this.list.get();
    this.loadWarnings();
  }

  private loadPage(query: ABP.PageQueryParams): Observable<PagedResultDto<PantryItemDto>> {
    this.state.set('loading');

    // skipHandleError: el error del listado lo muestra la propia pantalla (estado de
    // error con "Reintentar"). Sin esto, ABP además abriría su diálogo de error.
    return this.pantryItemService
      .getList(
        {
          skipCount: query.skipCount ?? 0,
          maxResultCount: query.maxResultCount ?? this.list.maxResultCount,
          sorting: query.sorting,
          status: this.statusForFilter(),
        },
        { skipHandleError: true },
      )
      .pipe(
        tap(result => this.showResult(result)),
        catchError(() => {
          this.state.set('error');
          return EMPTY;
        }),
      );
  }

  private loadWarnings(): void {
    // El panel es secundario: si falla, no se muestra y la lista sigue funcionando.
    // skipHandleError evita que ABP abra además su diálogo de error.
    this.pantryWarningService.getMyActiveList({ skipHandleError: true }).subscribe({
      next: result => this.warnings.set(result.items ?? []),
      error: () => this.warnings.set([]),
    });
  }

  private showResult(result: PagedResultDto<PantryItemDto>): void {
    const items = result.items ?? [];
    const totalCount = result.totalCount ?? 0;

    // Si se eliminó o consumió el último ítem de una página que no es la primera,
    // se vuelve a la página anterior (sigue el estado de carga).
    if (!items.length && totalCount > 0 && this.list.page > 0) {
      this.list.page = this.list.page - 1;
      return;
    }

    this.result.set({ items, totalCount });
    this.state.set(totalCount > 0 ? 'loaded' : 'empty');
  }

  private statusForFilter(): PantryItemStatus | undefined {
    switch (this.filter()) {
      case 'active':
        return PantryItemStatus.Active;
      case 'consumed':
        return PantryItemStatus.Consumed;
      default:
        return undefined;
    }
  }

  // --- Edición -------------------------------------------------------------

  edit(item: PantryItemDto): void {
    this.selectedItem.set(item);
    this.dateBadInput = false;
    this.form.reset({
      quantity: item.quantity ?? null,
      unit: item.unit ?? '',
      expirationDate: item.expirationDate ?? '',
    });
    this.isModalOpen.set(true);
  }

  onDateInput(input: HTMLInputElement): void {
    this.dateBadInput = input.validity?.badInput ?? false;
    this.form.controls.expirationDate.updateValueAndValidity();
  }

  showError(controlName: 'quantity' | 'unit' | 'expirationDate', error: string): boolean {
    const control = this.form.controls[controlName];
    return control.hasError(error) && (control.dirty || control.touched);
  }

  save(): void {
    const item = this.selectedItem();
    if (!item?.id || this.saving()) {
      return;
    }

    // Datos inválidos: se muestran los mensajes y NO se llama al servidor.
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.pantryItemService
      .update(item.id, this.toUpdateDto())
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.form.markAsPristine();
          this.isModalOpen.set(false);
          this.toaster.success('::Pantry:SavedSuccessfully');
          this.list.get();
        },
        // Si el servidor rechaza los datos, el manejador de errores de ABP muestra su
        // mensaje. El modal sigue abierto con lo que el usuario ingresó.
        error: () => undefined,
      });
  }

  private toUpdateDto(): UpdatePantryItemDto {
    const { quantity, unit, expirationDate } = this.form.getRawValue();
    const trimmedUnit = unit?.trim();

    // Campo vacío = dato no disponible (RF-09): se envía sin valor y el servidor
    // guarda null. No se inventa un valor por defecto.
    return {
      quantity: quantity === null || quantity === undefined ? undefined : Number(quantity),
      unit: trimmedUnit ? trimmedUnit : undefined,
      expirationDate: expirationDate ? expirationDate : undefined,
    };
  }

  // --- Nota privada (RF-14) --------------------------------------------------

  /** Se puede abrir en cualquier ítem, también en los consumidos (historial). */
  openNote(item: PantryItemDto): void {
    this.noteItem.set(item);
    this.noteForm.reset({ note: item.note ?? '' });
    this.isNoteModalOpen.set(true);
  }

  showNoteError(): boolean {
    const control = this.noteForm.controls.note;
    return control.hasError('maxlength') && (control.dirty || control.touched);
  }

  saveNote(): void {
    const item = this.noteItem();
    if (!item?.id || this.savingNote()) {
      return;
    }

    // Nota demasiado larga: se muestra el mensaje y NO se llama al servidor.
    if (this.noteForm.invalid) {
      this.noteForm.markAllAsTouched();
      return;
    }

    // Nota vacía = sin nota: se envía sin valor y el servidor la borra.
    const note = this.noteForm.getRawValue().note?.trim();

    this.savingNote.set(true);
    this.pantryItemService
      .updateNote(item.id, { note: note ? note : undefined })
      .pipe(finalize(() => this.savingNote.set(false)))
      .subscribe({
        next: () => {
          this.noteForm.markAsPristine();
          this.isNoteModalOpen.set(false);
          this.toaster.success('::Pantry:NoteSavedSuccessfully');
          this.list.get();
        },
        // Si el servidor la rechaza, el manejador de errores de ABP muestra su mensaje
        // y el modal sigue abierto con lo que el usuario escribió.
        error: () => undefined,
      });
  }

  // --- Consumo y eliminación -------------------------------------------------

  markAsConsumed(item: PantryItemDto): void {
    if (!item.id || this.busyItemId()) {
      return;
    }

    this.busyItemId.set(item.id);
    this.pantryItemService
      .markAsConsumed(item.id)
      .pipe(finalize(() => this.busyItemId.set(null)))
      .subscribe({
        next: () => {
          this.toaster.success('::Pantry:ConsumedSuccessfully', undefined, {
            messageLocalizationParams: [item.productName ?? ''],
          });
          this.list.get();
          this.loadWarnings();
        },
        error: () => undefined, // mensaje del manejador de errores de ABP
      });
  }

  delete(item: PantryItemDto): void {
    if (!item.id || this.busyItemId()) {
      return;
    }

    const id = item.id;
    this.confirmation
      .warn('::Pantry:DeleteConfirmationMessage', '::Pantry:DeleteConfirmationTitle', {
        messageLocalizationParams: [item.productName ?? ''],
        yesText: '::Pantry:Delete',
        cancelText: '::Pantry:Cancel',
      })
      .subscribe(status => {
        // Cancelar o cerrar el diálogo: no se invoca al servidor.
        if (status !== Confirmation.Status.confirm) {
          return;
        }

        this.busyItemId.set(id);
        this.pantryItemService
          .delete(id)
          .pipe(finalize(() => this.busyItemId.set(null)))
          .subscribe({
            next: () => {
              this.toaster.success('::Pantry:DeletedSuccessfully');
              this.list.get();
              this.loadWarnings();
            },
            error: () => undefined, // mensaje del manejador de errores de ABP
          });
      });
  }
}
