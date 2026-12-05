import { Location } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { Subject, catchError, of, switchMap } from 'rxjs';
import {
  ExternalProductLookupResultDto,
  ExternalProductLookupService,
  ExternalProductLookupStatus,
} from '../../proxy/external-products';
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
 * TP final (F1-2) - Detalle de un producto de Open Food Facts (RF-07, RF-09, regla 1).
 *
 * - Ruta /products/external/:barcode (authGuard). Consulta con el proxy generado
 *   ExternalProductLookupService: no hay HttpClient ni tipos propios para la API.
 * - Dato faltante (RF-09): si el campo está en missingFields (o vino vacío) se muestra
 *   "No disponible"; nunca se inventa un valor.
 * - Regla 1: leyenda de la fuente y aviso de que no es consejo médico.
 * - La plantilla deja dos contenedores vacíos señalizados: acciones (Frente 2) y
 *   advertencia de preferencias (Frente 3), para que cada frente agregue lo suyo sin conflictos.
 */
@Component({
  selector: 'app-external-product-detail',
  templateUrl: './external-product-detail.component.html',
  styleUrl: './external-product-detail.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalizationPipe],
})
export class ExternalProductDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);
  private readonly lookupService = inject(ExternalProductLookupService);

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

  /** true si el proveedor no informó el dato (RF-09). */
  isMissing(fieldName: string): boolean {
    return this.product()?.missingFields?.includes(fieldName) ?? true;
  }

  private load(barcode: string): void {
    this.barcode.set(barcode);
    this.product.set(null);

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
