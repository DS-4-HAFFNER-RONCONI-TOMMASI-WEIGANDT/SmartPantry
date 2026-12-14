import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ABP, ListService, LocalizationPipe, PagedResultDto } from '@abp/ng.core';
import { NgbPagination } from '@ng-bootstrap/ng-bootstrap';
import { EMPTY, Observable, catchError, tap } from 'rxjs';
import {
  AllergenLabel,
  toAllergenLabel,
  validNovaGroup,
  validNutriScore,
} from '../../products/product-labels';
import { ProductDto, ProductService } from '../../proxy/products';

/** Estados de la pantalla: carga, error, sin productos y resultados. */
export type AdminProductsState = 'loading' | 'error' | 'empty' | 'loaded';

/** Página que se muestra (totalCount siempre definido). */
export interface AdminProductsPage {
  items: ProductDto[];
  totalCount: number;
}

/** Un dato del producto: su etiqueta y su valor (null = el proveedor no lo informó). */
export interface ProductField {
  name: string;
  labelKey: string;
  value: string | null;
}

/**
 * HU-05 - Productos internos y su auditoría, para el administrador.
 *
 * - Solo lectura: no edita ni borra. Esas operaciones siguen protegidas en la API con
 *   el permiso TP04.Products.Manage.
 * - Auditoría: usa las fechas que ABP ya guarda en cada producto (AuditedAggregateRoot).
 */
@Component({
  selector: 'app-admin-products',
  templateUrl: './admin-products.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, LocalizationPipe, NgbPagination],
  providers: [ListService],
})
export class AdminProductsComponent {
  readonly list = inject(ListService);
  private readonly productService = inject(ProductService);

  readonly state = signal<AdminProductsState>('loading');
  readonly page = signal<AdminProductsPage>({ items: [], totalCount: 0 });

  /** Orden que se manda al servidor. Vacío = el del servidor, por nombre. */
  readonly sorting = signal('');

  constructor() {
    // ListService arma skipCount / maxResultCount y vuelve a pedir la página cada vez
    // que se llama a list.get() o cambia la página.
    this.list
      .hookToQuery(query => this.loadPage(query))
      .pipe(takeUntilDestroyed())
      .subscribe();
  }

  changeSorting(sorting: string): void {
    this.sorting.set(sorting);
    this.list.page = 0;
    this.list.get();
  }

  retry(): void {
    this.list.get();
  }

  onPageChange(page: number): void {
    this.list.page = page - 1; // ngb-pagination empieza en 1, ListService en 0
  }

  /** Datos de texto del producto. RF-09: lo que falta queda en null, no se inventa. */
  fields(product: ProductDto): ProductField[] {
    return [
      this.field('brand', 'Brand', product.brand),
      this.field('barcode', 'Barcode', product.barcode),
      this.field('categories', 'Categories', product.categories?.join(', ')),
      this.field('ingredients', 'Ingredients', product.ingredientsText),
      this.field('nutriscore', 'NutriScore', validNutriScore(product.nutriScore)?.toUpperCase()),
      this.field('nova', 'NovaGroup', validNovaGroup(product.novaGroup)?.toString()),
    ];
  }

  allergens(product: ProductDto): AllergenLabel[] {
    return (product.allergenTags ?? []).map(toAllergenLabel);
  }

  private field(name: string, label: string, value: string | null | undefined): ProductField {
    // Los textos ExternalProduct:* ya existen para el detalle del producto.
    return { name, labelKey: `::ExternalProduct:${label}`, value: value || null };
  }

  private loadPage(query: ABP.PageQueryParams): Observable<PagedResultDto<ProductDto>> {
    this.state.set('loading');

    // skipHandleError: el error lo muestra esta pantalla (con "Reintentar"). Sin esto,
    // ABP además abriría su propio diálogo de error.
    return this.productService
      .getList(
        {
          sorting: this.sorting() || undefined,
          skipCount: query.skipCount ?? 0,
          maxResultCount: query.maxResultCount ?? this.list.maxResultCount,
        },
        { skipHandleError: true },
      )
      .pipe(
        tap(result => {
          const items = result.items ?? [];
          this.page.set({ items, totalCount: result.totalCount ?? items.length });
          this.state.set(items.length ? 'loaded' : 'empty');
        }),
        catchError(() => {
          this.state.set('error');
          return EMPTY;
        }),
      );
  }
}
