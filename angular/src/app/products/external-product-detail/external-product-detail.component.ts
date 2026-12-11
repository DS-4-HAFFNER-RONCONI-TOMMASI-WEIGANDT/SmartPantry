import { Location } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { Subject, catchError, finalize, of, switchMap } from 'rxjs';
import {
  ExternalProductLookupResultDto,
  ExternalProductLookupService,
  ExternalProductLookupStatus,
} from '../../proxy/external-products';
import { PreferenceWarningDto } from '../../proxy/preferences';
import { ProductService } from '../../proxy/products';
import { PreferenceWarningComponent } from '../../shared/preference-warning/preference-warning.component';
import { AddToPantryComponent, AddToPantryResult } from '../add-to-pantry/add-to-pantry.component';
import { notSavedMessageKey } from '../add-to-pantry/product-save.messages';
import { AllergenLabel, toAllergenLabel, validNovaGroup, validNutriScore } from '../product-labels';

/**
 * Estados de la pantalla:
 * - loading: esperando la respuesta;
 * - found: hay datos;
 * - notFound / rateLimited / unavailable: estados que devuelve nuestro backend;
 * - invalid: el código de la URL no tiene 8 a 14 dígitos (no se llama al servidor);
 * - error: no se pudo hablar con nuestro backend (red, 500...).
 */
export type ExternalProductDetailState =
  | 'loading'
  | 'found'
  | 'notFound'
  | 'rateLimited'
  | 'unavailable'
  | 'invalid'
  | 'error';

/** Mismo formato que ExternalProductConsts.BarcodePattern del servidor (sin espacios). */
const BARCODE_PATTERN = /^[0-9]{8,14}$/;

/** Nombres de MissingFields (constantes de ExternalProductLookupResultDto). */
export const FIELD = {
  name: 'Name',
  brand: 'Brand',
  imageUrl: 'ImageUrl',
  categories: 'Categories',
  ingredientsText: 'IngredientsText',
  allergenTags: 'AllergenTags',
  nutriScore: 'NutriScore',
  novaGroup: 'NovaGroup',
} as const;

/**
 * TP final - Detalle de un producto de Open Food Facts (RF-07, RF-09, regla 1).
 *
 * - Ruta /products/external/:barcode (authGuard). Consulta con el proxy generado
 *   ExternalProductLookupService: no hay HttpClient ni tipos propios para la API.
 * - Dato faltante (RF-09): si el campo está en missingFields (o vino vacío) se muestra
 *   "No disponible"; nunca se inventa un valor.
 * - Regla 1: leyenda de la fuente y aviso de que no es consejo médico.
 * - La plantilla tiene dos contenedores señalizados: acciones (RF-08 / RF-10) y
 *   advertencia por preferencias (RF-12).
 *
 * TP final - Advertencia por preferencias (RF-12 / HU-04):
 * - Al abrir el detalle se muestra la advertencia de la consulta (datos del proveedor).
 * - Después de guardar o agregar se reemplaza por la que devuelve el servidor con los
 *   datos guardados del producto. La calcula siempre el servidor; acá solo se muestra.
 *
 * TP final - Acciones (RF-08 / RF-10):
 * - "Guardar producto" lo guarda en el catálogo interno con saveFromExternal. El servidor
 *   nunca duplica el código: si ya estaba, avisa "Ya estaba guardado".
 * - "Agregar a mi despensa" abre el modal AddToPantryComponent. Si el producto no estaba
 *   guardado, el modal lo guarda primero.
 */
@Component({
  selector: 'app-external-product-detail',
  templateUrl: './external-product-detail.component.html',
  styleUrl: './external-product-detail.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalizationPipe, RouterLink, AddToPantryComponent, PreferenceWarningComponent],
})
export class ExternalProductDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);
  private readonly lookupService = inject(ExternalProductLookupService);
  private readonly productService = inject(ProductService);
  private readonly toaster = inject(ToasterService);

  readonly field = FIELD;

  readonly state = signal<ExternalProductDetailState>('loading');
  readonly barcode = signal('');
  readonly product = signal<ExternalProductLookupResultDto | null>(null);

  /** Alérgenos listos para mostrar (conocidos con su texto localizado, el resto legible). */
  readonly allergens = computed<AllergenLabel[]>(() =>
    (this.product()?.allergenTags ?? []).map(tag => toAllergenLabel(tag)),
  );

  readonly nutriScore = computed(() => validNutriScore(this.product()?.nutriScore));
  readonly novaGroup = computed(() => validNovaGroup(this.product()?.novaGroup));

  /** RF-12: advertencia que se muestra (la de la consulta, o la del último guardado/alta). */
  readonly preferenceWarning = signal<PreferenceWarningDto | null>(null);

  // --- Acciones: guardar y agregar a mi despensa (RF-08 / RF-10) -----------
  /** Id del producto en el catálogo interno, una vez guardado. null = todavía no se guardó. */
  readonly savedProductId = signal<string | null>(null);
  readonly savingProduct = signal(false);
  readonly isAddModalOpen = signal(false);
  /** true después de agregarlo a la despensa: se muestra el acceso a Mi despensa. */
  readonly addedToPantry = signal(false);

  /** Nombre para el título del modal. Sin nombre se usa el código (no se inventa uno). */
  readonly productTitle = computed(() => this.product()?.name || this.barcode());

  /** Cada pedido nuevo (cambio de código o "Reintentar") pasa por acá. */
  private readonly requests = new Subject<string>();

  constructor() {
    // switchMap: si llega un pedido nuevo, se descarta la respuesta del anterior.
    this.requests
      .pipe(
        switchMap(barcode =>
          // skipHandleError: el error lo muestra esta pantalla (estado "error" con
          // Reintentar). Sin esto, ABP además abriría su propio diálogo de error.
          this.lookupService.getByBarcode({ barcode }, { skipHandleError: true }).pipe(
            catchError(() => of(null)),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe(result => this.showResult(result));

    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(params => {
      this.load((params.get('barcode') ?? '').trim());
    });
  }

  retry(): void {
    this.load(this.barcode());
  }

  back(): void {
    this.location.back();
  }

  /**
   * RF-08: guarda el producto en el catálogo interno. Con un estado sin producto
   * (no encontrado, límite de consultas, servicio caído) solo avisa: no hay error 500.
   * Los errores de comunicación los muestra el manejador de errores de ABP.
   */
  saveProduct(): void {
    if (this.savingProduct()) {
      return;
    }

    this.savingProduct.set(true);
    this.productService
      .saveFromExternal({ barcode: this.barcode() })
      .pipe(finalize(() => this.savingProduct.set(false)))
      .subscribe({
        next: result => {
          if (result.status !== ExternalProductLookupStatus.Found || !result.product?.id) {
            this.toaster.warn(notSavedMessageKey(result.status));
            return;
          }

          this.savedProductId.set(result.product.id);
          // RF-12: ahora con los datos guardados del producto.
          this.preferenceWarning.set(result.preferenceWarning ?? null);
          if (result.alreadyExisted) {
            this.toaster.info('::ProductSave:AlreadySaved');
          } else {
            this.toaster.success('::ProductSave:Saved');
          }
        },
        error: () => undefined,
      });
  }

  openAddToPantry(): void {
    this.isAddModalOpen.set(true);
  }

  /** RF-10: el modal ya creó el ítem (y, si hizo falta, guardó el producto). */
  onAddedToPantry(result: AddToPantryResult): void {
    this.savedProductId.set(result.productId);
    this.addedToPantry.set(true);
    // RF-12: la advertencia del ítem agregado (datos guardados del producto).
    this.preferenceWarning.set(result.item.preferenceWarning ?? null);
  }

  /** true si el proveedor no informó el dato (RF-09). */
  isMissing(fieldName: string): boolean {
    return this.product()?.missingFields?.includes(fieldName) ?? true;
  }

  private load(barcode: string): void {
    this.barcode.set(barcode);
    this.product.set(null);
    this.preferenceWarning.set(null);
    // Otro producto: las acciones vuelven a empezar.
    this.savedProductId.set(null);
    this.addedToPantry.set(false);
    this.isAddModalOpen.set(false);

    // Código con formato inválido: se avisa sin llamar al servidor.
    if (!BARCODE_PATTERN.test(barcode)) {
      this.state.set('invalid');
      return;
    }

    this.state.set('loading');
    this.requests.next(barcode);
  }

  private showResult(result: ExternalProductLookupResultDto | null): void {
    if (!result) {
      this.state.set('error');
      return;
    }

    switch (result.status) {
      case ExternalProductLookupStatus.Found:
        this.product.set(result);
        // RF-12: con los datos del proveedor (el producto puede no estar guardado).
        this.preferenceWarning.set(result.preferenceWarning ?? null);
        this.state.set('found');
        break;
      case ExternalProductLookupStatus.NotFound:
        this.state.set('notFound');
        break;
      case ExternalProductLookupStatus.RateLimited:
        this.state.set('rateLimited');
        break;
      default:
        this.state.set('unavailable');
        break;
    }
  }
}
