import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { LocalizationPipe } from '@abp/ng.core';
import {
  ButtonComponent,
  ModalCloseDirective,
  ModalComponent,
  ToasterService,
} from '@abp/ng.theme.shared';
import { EMPTY, Observable, finalize, map, of, switchMap } from 'rxjs';
import { ExternalProductLookupStatus } from '../../proxy/external-products';
import { CreatePantryItemDto, PantryItemDto, PantryItemService } from '../../proxy/pantry-items';
import { ProductService } from '../../proxy/products';
import { PANTRY_ITEM_RULES, expirationDateValidator } from '../../pantry/pantry-item.validators';
import { notSavedMessageKey } from './product-save.messages';

/** Lo que avisa el modal al terminar: el ítem creado y el producto guardado que usa. */
export interface AddToPantryResult {
  productId: string;
  item: PantryItemDto;
}

/**
 * TP final - Modal "Agregar a mi despensa" (RF-10, con RF-08 si hace falta).
 *
 * - Cantidad, unidad y vencimiento son opcionales y se validan con las MISMAS reglas
 *   que la edición de Mi despensa (pantry-item.validators.ts). El servidor vuelve a
 *   validar y es quien decide.
 * - Si el producto todavía no está guardado (no hay productId), primero lo guarda con
 *   saveFromExternal y recién después crea el ítem. Si no se pudo guardar (no
 *   encontrado, límite de consultas, servicio caído), avisa y no crea nada.
 * - El propietario del ítem no viaja: lo decide el servidor con el usuario actual.
 * - Quien lo usa lo muestra con @if y lo quita al recibir "closed": cada vez que se
 *   abre empieza con el formulario vacío.
 */
@Component({
  selector: 'app-add-to-pantry',
  templateUrl: './add-to-pantry.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LocalizationPipe, ModalComponent, ModalCloseDirective, ButtonComponent],
})
export class AddToPantryComponent {
  private readonly productService = inject(ProductService);
  private readonly pantryItemService = inject(PantryItemService);
  private readonly toaster = inject(ToasterService);
  private readonly fb = inject(FormBuilder);

  /** Código del producto externo (se usa para guardarlo si todavía no está guardado). */
  readonly barcode = input.required<string>();
  /** Id del producto guardado; null si todavía no se guardó. */
  readonly productId = input<string | null>(null);
  /** Nombre para el título del modal. */
  readonly productName = input('');

  readonly added = output<AddToPantryResult>();
  readonly closed = output<void>();

  readonly rules = PANTRY_ITEM_RULES;
  readonly visible = signal(true);
  readonly saving = signal(false);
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

  onVisibleChange(visible: boolean): void {
    this.visible.set(visible);
    if (!visible) {
      this.closed.emit();
    }
  }

  onDateInput(input: HTMLInputElement): void {
    this.dateBadInput = input.validity?.badInput ?? false;
    this.form.controls.expirationDate.updateValueAndValidity();
  }

  showError(controlName: 'quantity' | 'unit' | 'expirationDate', error: string): boolean {
    const control = this.form.controls[controlName];
    return control.hasError(error) && (control.dirty || control.touched);
  }

  add(): void {
    if (this.saving()) {
      return;
    }

    // Datos inválidos: se muestran los mensajes y NO se llama al servidor.
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.ensureProductId()
      .pipe(
        // Sin producto guardado no se crea el ítem (EMPTY termina sin emitir).
        switchMap(productId =>
          productId
            ? this.pantryItemService
                .create(this.toCreateDto(productId))
                .pipe(map(item => ({ productId, item })))
            : EMPTY,
        ),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: result => {
          this.toaster.success('::AddToPantry:Added');
          this.added.emit(result);
          this.onVisibleChange(false);
        },
        // Si el servidor rechaza, el manejador de errores de ABP muestra su mensaje y
        // el modal sigue abierto con lo que el usuario ingresó.
        error: () => undefined,
      });
  }

  /**
   * Devuelve el id del producto guardado. Si todavía no está guardado, lo guarda
   * (RF-08). Si el proveedor no lo devuelve, avisa y devuelve null.
   */
  private ensureProductId(): Observable<string | null> {
    const productId = this.productId();
    if (productId) {
      return of(productId);
    }

    return this.productService.saveFromExternal({ barcode: this.barcode() }).pipe(
      map(result => {
        if (result.status === ExternalProductLookupStatus.Found && result.product?.id) {
          return result.product.id;
        }

        this.toaster.warn(notSavedMessageKey(result.status));
        return null;
      }),
    );
  }

  private toCreateDto(productId: string): CreatePantryItemDto {
    const { quantity, unit, expirationDate } = this.form.getRawValue();
    const trimmedUnit = unit?.trim();

    // Campo vacío = dato no disponible (RF-09): se envía sin valor y el servidor
    // guarda null. No se inventa un valor por defecto. Igual que en Mi despensa.
    return {
      productId,
      quantity: quantity === null || quantity === undefined ? undefined : Number(quantity),
      unit: trimmedUnit ? trimmedUnit : undefined,
      expirationDate: expirationDate ? expirationDate : undefined,
    };
  }
}
