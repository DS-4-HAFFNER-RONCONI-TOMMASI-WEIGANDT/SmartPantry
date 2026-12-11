import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { LIST_QUERY_DEBOUNCE_TIME, LocalizationPipe } from '@abp/ng.core';
import { NEVER, Observable, of, throwError } from 'rxjs';
import {
  ExternalProductLookupStatus,
  ExternalProductSearchResultDto,
  ExternalProductSearchService,
  ExternalProductSummaryDto,
} from '../../proxy/external-products';
import { ProductSearchComponent } from './product-search.component';

// ---------------------------------------------------------------------------
// Dobles de prueba: sin red ni servidor. El proxy generado y el Router se
// reemplazan por mocks; el pipe de localización devuelve la clave.
// ---------------------------------------------------------------------------

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return params.length ? `${key}(${params.join(',')})` : key;
  }
}

const NUTELLA: ExternalProductSummaryDto = {
  barcode: '3017620422003',
  name: 'Nutella',
  brand: 'Ferrero',
  imageUrl: 'https://images.openfoodfacts.org/front.jpg',
  nutriScore: 'e',
};

// RF-09: sin nombre, sin marca, sin imagen y sin Nutri-Score.
const UNKNOWN: ExternalProductSummaryDto = {
  barcode: '7790000000001',
  name: null,
  brand: null,
  imageUrl: null,
  nutriScore: null,
};

function found(items: ExternalProductSummaryDto[], totalCount = items.length): Observable<ExternalProductSearchResultDto> {
  return of({ status: ExternalProductLookupStatus.Found, totalCount, items });
}

function withStatus(status: ExternalProductLookupStatus): Observable<ExternalProductSearchResultDto> {
  return of({ status, totalCount: 0, items: [] });
}

describe('ProductSearchComponent', () => {
  let fixture: ComponentFixture<ProductSearchComponent>;
  let component: ProductSearchComponent;
  let service: { search: ReturnType<typeof vi.fn> };
  let router: { navigate: ReturnType<typeof vi.fn> };

  async function create(search: () => Observable<ExternalProductSearchResultDto> = () => found([NUTELLA])) {
    service = { search: vi.fn(search) };
    router = { navigate: vi.fn() };

    TestBed.configureTestingModule({
      imports: [ProductSearchComponent],
      providers: [
        { provide: ExternalProductSearchService, useValue: service },
        { provide: Router, useValue: router },
        // Sin espera entre cambios de página y petición: la prueba es sincrónica.
        { provide: LIST_QUERY_DEBOUNCE_TIME, useValue: 0 },
      ],
    });
    TestBed.overrideComponent(ProductSearchComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(ProductSearchComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function queryAll(selector: string): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll(`[data-test="${selector}"]`));
  }

  function type(value: string): void {
    const input = query('search-input') as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  /** Simula Enter / botón Buscar (envío del formulario). */
  function submit(value: string): void {
    type(value);
    (query('search-form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  // -------------------------------------------------------------------------
  // Sin búsqueda todavía y validación
  // -------------------------------------------------------------------------

  it('al abrir la pantalla NO llama al servidor y muestra la ayuda inicial', async () => {
    await create();

    expect(component.state()).toBe('idle');
    expect(query('search-idle')).not.toBeNull();
    expect(service.search).not.toHaveBeenCalled();
  });

  it('NO busca con cada tecla: solo al enviar el formulario', async () => {
    await create();

    type('n');
    type('nu');
    type('nutella');

    expect(service.search).not.toHaveBeenCalled();
  });

  it.each(['', '   ', 'a', '  a  '])('con texto vacío o muy corto (%j) muestra el mensaje y NO llama al servidor', async text => {
    await create();

    submit(text);

    expect(service.search).not.toHaveBeenCalled();
    expect(router.navigate).not.toHaveBeenCalled();
    expect(query('search-text-error')?.textContent?.trim()).toBe('::Search:Validation:MinLength(2)');
  });

  // -------------------------------------------------------------------------
  // Código o texto
  // -------------------------------------------------------------------------

  it.each(['3017620422003', '12345670', '  10012345678902  '])(
    'con 8 a 14 dígitos (%j) abre el detalle por código sin buscar por texto',
    async text => {
      await create();

      submit(text);

      expect(router.navigate).toHaveBeenCalledWith(['/products/external', text.trim()]);
      expect(service.search).not.toHaveBeenCalled();
    },
  );

  it('con 7 dígitos busca por texto (no es un código válido)', async () => {
    await create();

    submit('1234567');

    expect(router.navigate).not.toHaveBeenCalled();
    expect(service.search).toHaveBeenCalledWith(
      expect.objectContaining({ text: '1234567' }),
      { skipHandleError: true },
    );
  });

  it('con texto busca con el proxy, paginado y manejando el error en la pantalla', async () => {
    await create();

    submit('  nutella  ');

    expect(service.search).toHaveBeenCalledTimes(1);
    expect(service.search).toHaveBeenCalledWith(
      { text: 'nutella', skipCount: 0, maxResultCount: 10 },
      { skipHandleError: true },
    );
  });

  // -------------------------------------------------------------------------
  // Estados
  // -------------------------------------------------------------------------

  it('muestra el estado de carga mientras la respuesta está pendiente', async () => {
    await create(() => NEVER);

    submit('nutella');

    expect(component.state()).toBe('loading');
    expect(query('search-loading')).not.toBeNull();
    expect((query('search-submit') as HTMLButtonElement).disabled).toBe(true);
  });

  it('muestra los resultados y comunica los datos faltantes sin inventar valores (RF-09)', async () => {
    await create(() => found([NUTELLA, UNKNOWN]));

    submit('nutella');

    expect(component.state()).toBe('loaded');
    const items = queryAll('search-item');
    expect(items.length).toBe(2);

    const nutella = items[0];
    expect(nutella.querySelector('[data-test="search-item-name"]')?.textContent?.trim()).toBe('Nutella');
    expect(nutella.querySelector('[data-test="search-item-brand"]')?.textContent?.trim()).toBe('Ferrero');
    expect(nutella.querySelector('[data-test="search-item-nutriscore"]')?.textContent?.trim()).toBe('E');
    expect(nutella.querySelector('[data-test="search-item-image"]')).not.toBeNull();

    const unknown = items[1];
    expect(unknown.querySelector('[data-test="search-item-name"]')?.textContent?.trim()).toBe(
      '::ExternalProduct:NameNotAvailable',
    );
    expect(unknown.querySelector('[data-test="search-item-no-image"]')?.textContent?.trim()).toBe(
      '::ExternalProduct:NoImage',
    );
    expect(unknown.querySelector('[data-test="search-item-brand"]')).toBeNull();
    expect(unknown.querySelector('[data-test="search-item-nutriscore"]')).toBeNull();
  });

  it('muestra "No se encontraron productos" cuando no hay resultados', async () => {
    await create(() => withStatus(ExternalProductLookupStatus.NotFound));

    submit('zzzzzz');

    expect(component.state()).toBe('empty');
    expect(query('search-empty')?.textContent?.trim()).toBe('::Search:Empty');
  });

  it('muestra el límite de solicitudes con opción de reintentar', async () => {
    await create(() => withStatus(ExternalProductLookupStatus.RateLimited));

    submit('nutella');

    expect(component.state()).toBe('rateLimited');
    expect(query('search-rate-limited')?.textContent).toContain('::Search:RateLimited');
    expect(query('search-retry')).not.toBeNull();
  });

  it('muestra proveedor no disponible y al reintentar vuelve a buscar', async () => {
    await create(() => withStatus(ExternalProductLookupStatus.Unavailable));
    submit('nutella');
    expect(component.state()).toBe('unavailable');

    service.search.mockImplementation(() => found([NUTELLA]));
    query('search-retry')!.click();
    fixture.detectChanges();

    expect(service.search).toHaveBeenCalledTimes(2);
    expect(component.state()).toBe('loaded');
  });

  it('si falla la comunicación con el servidor muestra el error con Reintentar', async () => {
    await create(() => throwError(() => ({ status: 0 })));

    submit('nutella');

    expect(component.state()).toBe('error');
    expect(query('search-error')?.textContent).toContain('::Search:LoadError');
    expect(query('search-retry')).not.toBeNull();
  });

  // -------------------------------------------------------------------------
  // Paginación y navegación
  // -------------------------------------------------------------------------

  it('al cambiar de página pide la página siguiente con el mismo texto', async () => {
    await create(() => found([NUTELLA], 35));
    submit('nutella');

    component.onPageChange(2);
    fixture.detectChanges();

    expect(service.search).toHaveBeenLastCalledWith(
      { text: 'nutella', skipCount: 10, maxResultCount: 10 },
      { skipHandleError: true },
    );
  });

  it('una búsqueda nueva vuelve a la primera página', async () => {
    await create(() => found([NUTELLA], 35));
    submit('nutella');
    component.onPageChange(3);
    fixture.detectChanges();

    submit('galletitas');

    expect(service.search).toHaveBeenLastCalledWith(
      { text: 'galletitas', skipCount: 0, maxResultCount: 10 },
      { skipHandleError: true },
    );
  });

  it('muestra el paginado solo si hay más resultados que los de una página', async () => {
    await create(() => found([NUTELLA], 35));
    submit('nutella');

    expect(fixture.nativeElement.querySelector('ngb-pagination')).not.toBeNull();
  });

  it('un click en un resultado abre su detalle', async () => {
    await create(() => found([NUTELLA]));
    submit('nutella');

    query('search-item-open')!.click();

    expect(router.navigate).toHaveBeenCalledWith(['/products/external', '3017620422003']);
  });

  it('muestra la fuente de los datos y el aviso de que no es consejo médico', async () => {
    await create();

    expect(query('search-legend')?.textContent).toContain('::ExternalProduct:SourceLegend');
    expect(query('search-legend')?.textContent).toContain('::ExternalProduct:MedicalDisclaimer');
  });
});
