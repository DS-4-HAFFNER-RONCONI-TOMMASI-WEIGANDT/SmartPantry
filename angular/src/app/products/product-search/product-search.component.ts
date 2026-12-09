import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ABP, ListService, LocalizationPipe } from '@abp/ng.core';
import { NgbPagination } from '@ng-bootstrap/ng-bootstrap';
import { EMPTY, Observable, catchError, tap } from 'rxjs';
import {
  ExternalProductLookupStatus,
  ExternalProductSearchResultDto,
  ExternalProductSearchService,
  ExternalProductSummaryDto,
} from '../../proxy/external-products';
import { validNutriScore } from '../product-labels';

/**
 * Estados de la pantalla:
 * - idle: todavía no se buscó nada (no se llama al servidor);
 * - loading / loaded / empty: búsqueda en curso, con resultados, sin resultados;
 * - rateLimited / unavailable: estados que devuelve nuestro backend;
 * - error: no se pudo hablar con nuestro backend (red, 500...).
 */
export type ProductSearchState =
  | 'idle'
  | 'loading'
  | 'loaded'
  | 'empty'
  | 'rateLimited'
  | 'unavailable'
  | 'error';

/** Mismas reglas que el servidor (ExternalProductConsts). */
export const SEARCH_RULES = {
  minTextLength: 2,
  maxTextLength: 100,
  /** 8 a 14 dígitos = código de barras: se abre el detalle directamente. */
  barcodePattern: /^[0-9]{8,14}$/,
  /**
   * Tope de resultados que se pueden recorrer con el paginado. Search-a-licious puede
   * informar miles de coincidencias; más allá de las primeras páginas no tiene sentido
   * (y Open Food Facts limita las búsquedas).
   */
  maxBrowsableResults: 1000,
} as const;

export interface ProductSearchPage {
  items: ExternalProductSummaryDto[];
  totalCount: number;
}

/**
 * TP final (F1-4) - Buscar productos en Open Food Facts (RF-05 y RF-06).
 *
 * - Un solo campo: si son 8 a 14 dígitos, abre el detalle por código (pantalla de F1-2);
 *   si es otro texto, busca por texto con paginado (ListService).
 * - Se busca solo al apretar Buscar o Enter, NUNCA con cada tecla: Open Food Facts
 *   limita la cantidad de búsquedas.
 * - Consume el backend solo con el proxy generado (ExternalProductSearchService).
 */
@Component({
  selector: 'app-product-search',
  templateUrl: './product-search.component.html',
  styleUrl: './product-search.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LocalizationPipe, NgbPagination],
  providers: [ListService],
})
export class ProductSearchComponent {
  readonly list = inject(ListService);
  private readonly searchService = inject(ExternalProductSearchService);
  private readonly router = inject(Router);

  readonly rules = SEARCH_RULES;

  readonly state = signal<ProductSearchState>('idle');
  readonly result = signal<ProductSearchPage>({ items: [], totalCount: 0 });

  /** Texto de la búsqueda actual (el que se mandó al servidor). Vacío = no buscar. */
  readonly searchText = signal('');

  readonly query = new FormControl('', {
    nonNullable: true,
    validators: [
      Validators.required,
      Validators.maxLength(SEARCH_RULES.maxTextLength),
      // El mínimo se cuenta sin los espacios de los extremos, igual que en el servidor.
      control => ((control.value as string)?.trim().length ?? 0) >= SEARCH_RULES.minTextLength
        ? null
        : { minTrimmedLength: true },
    ],
  });

  /** Formulario con un solo campo; [formGroup] habilita (ngSubmit) para Enter y el botón. */
  readonly form = new FormGroup({ query: this.query });

  constructor() {
    // ListService arma SkipCount / MaxResultCount y vuelve a pedir la página cada vez
    // que se llama a list.get() o cambia la página.
    this.list
      .hookToQuery(query => this.loadPage(query))
      .pipe(takeUntilDestroyed())
      .subscribe();
  }

  /** Botón Buscar o Enter (ngSubmit). */
  search(): void {
    if (this.query.invalid) {
      // Texto vacío o muy corto: se muestra el mensaje y NO se llama al servidor.
      this.query.markAsTouched();
      return;
    }

    const text = this.query.value.trim();

    if (SEARCH_RULES.barcodePattern.test(text)) {
      // RF-05: es un código de barras → detalle por código (F1-2).
      this.router.navigate(['/products/external', text]);
      return;
    }

    this.searchText.set(text);
    this.list.page = 0;
    this.list.get();
  }

  retry(): void {
    this.list.get();
  }

  onPageChange(page: number): void {
    this.list.page = page - 1; // ngb-pagination empieza en 1, ListService en 0
  }

  open(item: ExternalProductSummaryDto): void {
    if (item.barcode) {
      this.router.navigate(['/products/external', item.barcode]);
    }
  }

  nutriScore(item: ExternalProductSummaryDto): string | null {
    return validNutriScore(item.nutriScore);
  }

  /** Cantidad de resultados que se pueden recorrer con el paginado. */
  browsableCount(): number {
    return Math.min(this.result().totalCount, SEARCH_RULES.maxBrowsableResults);
  }

  showTextError(): boolean {
    return this.query.invalid && this.query.touched;
  }

  private loadPage(query: ABP.PageQueryParams): Observable<ExternalProductSearchResultDto> {
    const text = this.searchText();

    // Sin búsqueda todavía (por ejemplo, al abrir la pantalla): no se llama al servidor.
    if (!text) {
      return EMPTY;
    }

    this.state.set('loading');

    // skipHandleError: el error lo muestra esta pantalla (estado de error con
    // "Reintentar"). Sin esto, ABP además abriría su propio diálogo de error.
    return this.searchService
      .search(
        {
          text,
          skipCount: query.skipCount ?? 0,
          maxResultCount: query.maxResultCount ?? this.list.maxResultCount,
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

  private showResult(result: ExternalProductSearchResultDto): void {
    const items = result.items ?? [];

    switch (result.status) {
      case ExternalProductLookupStatus.Found:
        this.result.set({ items, totalCount: result.totalCount ?? items.length });
        this.state.set(items.length ? 'loaded' : 'empty');
        break;
      case ExternalProductLookupStatus.NotFound:
        this.result.set({ items: [], totalCount: 0 });
        this.state.set('empty');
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
