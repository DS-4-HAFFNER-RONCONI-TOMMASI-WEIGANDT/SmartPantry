import { DatePipe } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LIST_QUERY_DEBOUNCE_TIME, LocalizationPipe, PagedResultDto } from '@abp/ng.core';
import { NEVER, Observable, of, throwError } from 'rxjs';
import { ProductDto, ProductService } from '../../proxy/products';
import { AdminProductsComponent } from './admin-products.component';

// Dobles de prueba: sin red ni servidor. El proxy generado se reemplaza por un mock y
// el pipe de localización devuelve la clave, para comprobar qué texto se usa.

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string): string {
    return key;
  }
}

const NOT_AVAILABLE = '::ExternalProduct:NotAvailable';

const COMPLETE: ProductDto = {
  id: '1',
  barcode: '3017620422003',
  name: 'Nutella',
  brand: 'Ferrero',
  imageUrl: 'https://images.openfoodfacts.org/front.jpg',
  categories: ['Untables', 'Dulces'],
  ingredientsText: 'Azúcar, avellanas, leche',
  allergenTags: ['en:milk', 'en:kiwi-fruit'],
  nutriScore: 'e',
  novaGroup: 4,
  creationTime: '2026-12-01T10:00:00',
  lastModificationTime: '2026-12-05T18:30:00',
};

// RF-09: solo los datos obligatorios, y nunca modificado.
const INCOMPLETE: ProductDto = {
  id: '2',
  barcode: '7790000000001',
  name: 'Yerba',
  brand: null,
  imageUrl: null,
  categories: null,
  ingredientsText: null,
  allergenTags: null,
  nutriScore: null,
  novaGroup: null,
  creationTime: '2026-12-02T10:00:00',
};

function pageOf(items: ProductDto[], totalCount = items.length): Observable<PagedResultDto<ProductDto>> {
  return of({ items, totalCount });
}

describe('AdminProductsComponent', () => {
  let fixture: ComponentFixture<AdminProductsComponent>;
  let service: { getList: ReturnType<typeof vi.fn> };

  async function create(getList: () => Observable<PagedResultDto<ProductDto>> = () => pageOf([COMPLETE])) {
    service = { getList: vi.fn(getList) };

    TestBed.configureTestingModule({
      imports: [AdminProductsComponent],
      providers: [
        { provide: ProductService, useValue: service },
        // Sin espera entre cambios de página y petición: la prueba es sincrónica.
        { provide: LIST_QUERY_DEBOUNCE_TIME, useValue: 0 },
      ],
    });
    TestBed.overrideComponent(AdminProductsComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(AdminProductsComponent);
    await refresh();
  }

  async function refresh() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function text(selector: string): string {
    return query(selector)?.textContent?.trim() ?? '';
  }

  function texts(selector: string): string[] {
    const elements: HTMLElement[] = Array.from(
      fixture.nativeElement.querySelectorAll(`[data-test="${selector}"]`),
    );
    return elements.map(e => e.textContent?.trim() ?? '');
  }

  function lastInput() {
    return service.getList.mock.lastCall![0];
  }

  async function sortBy(value: string) {
    const select = query('products-sorting') as HTMLSelectElement;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await refresh();
  }

  async function goToPage(label: string) {
    const links: HTMLElement[] = Array.from(
      fixture.nativeElement.querySelectorAll('ngb-pagination a.page-link'),
    );
    links.find(l => l.textContent?.trim().startsWith(label))!.click();
    await refresh();
  }

  it('al abrir pide la primera página sin orden (el servidor ordena por nombre)', async () => {
    await create();

    expect(lastInput()).toEqual({ sorting: undefined, skipCount: 0, maxResultCount: 10 });
    expect(service.getList.mock.lastCall![1]).toEqual({ skipHandleError: true });
  });

  it('mientras carga muestra el indicador', async () => {
    await create(() => NEVER);

    expect(query('products-loading')).not.toBeNull();
  });

  it('si falla muestra el error y Reintentar vuelve a consultar', async () => {
    let fail = true;
    await create(() => (fail ? throwError(() => new Error('500')) : pageOf([COMPLETE])));
    expect(query('products-error')).not.toBeNull();

    fail = false;
    query('products-retry')!.click();
    await refresh();

    expect(query('products-error')).toBeNull();
    expect(text('product-name')).toBe('Nutella');
  });

  it('sin productos muestra el estado vacío', async () => {
    await create(() => pageOf([]));

    expect(query('products-empty')).not.toBeNull();
    expect(query('product-item')).toBeNull();
  });

  it('muestra los datos guardados del producto', async () => {
    await create();

    expect(text('product-name')).toBe('Nutella');
    expect(text('product-brand')).toBe('Ferrero');
    expect(text('product-barcode')).toBe('3017620422003');
    expect(text('product-categories')).toBe('Untables, Dulces');
    expect(text('product-ingredients')).toBe('Azúcar, avellanas, leche');
    expect(text('product-nutriscore')).toBe('E');
    expect(text('product-nova')).toBe('4');
    expect(query('product-image')!.getAttribute('src')).toBe(COMPLETE.imageUrl);
    // Alérgeno conocido: clave de localización. Desconocido: texto legible.
    expect(texts('product-allergen')).toEqual(['::Allergen:milk', 'kiwi fruit']);
  });

  it('RF-09: los datos faltantes se muestran como "No disponible"', async () => {
    await create(() => pageOf([INCOMPLETE]));

    for (const field of ['brand', 'categories', 'ingredients', 'nutriscore', 'nova', 'allergens']) {
      expect(text(`product-${field}`)).toBe(NOT_AVAILABLE);
    }
    expect(text('product-no-image')).toBe('::ExternalProduct:NoImage');
  });

  it('una lista de alérgenos vacía no es un dato faltante', async () => {
    await create(() => pageOf([{ ...COMPLETE, allergenTags: [] }]));

    expect(text('product-allergens')).toBe('::ExternalProduct:NoAllergensDetected');
  });

  it('auditoría: muestra las fechas de creación y de última modificación', async () => {
    await create();

    const date = new DatePipe('en-US');
    expect(text('product-created')).toBe(date.transform(COMPLETE.creationTime, 'short'));
    expect(text('product-modified')).toBe(date.transform(COMPLETE.lastModificationTime, 'short'));
  });

  it('auditoría: un producto nunca modificado dice "Sin modificaciones"', async () => {
    await create(() => pageOf([INCOMPLETE]));

    expect(text('product-modified')).toBe('::AdminProducts:NeverModified');
  });

  it('envía al servidor el orden elegido, y vacío vuelve al orden por nombre', async () => {
    await create();

    await sortBy('CreationTime desc');
    expect(lastInput().sorting).toBe('CreationTime desc');

    await sortBy('LastModificationTime desc');
    expect(lastInput().sorting).toBe('LastModificationTime desc');

    await sortBy('');
    expect(lastInput().sorting).toBeUndefined();
  });

  it('al cambiar de página pide la siguiente, y al cambiar el orden vuelve a la primera', async () => {
    await create(() => pageOf([COMPLETE], 25));

    await goToPage('2');
    expect(lastInput().skipCount).toBe(10);

    await sortBy('CreationTime desc');
    expect(lastInput()).toEqual({ sorting: 'CreationTime desc', skipCount: 0, maxResultCount: 10 });
  });

  it('si entran en una sola página no muestra el paginado', async () => {
    await create();

    expect(fixture.nativeElement.querySelector('ngb-pagination')).toBeNull();
  });

  it('es de solo lectura: cada producto no tiene botones ni enlaces', async () => {
    await create();

    expect(query('product-item')!.querySelectorAll('button, a').length).toBe(0);
  });

  it('muestra la fuente de los datos y el aviso médico', async () => {
    await create();

    expect(text('products-legend')).toContain('::ExternalProduct:SourceLegend');
    expect(text('products-legend')).toContain('::ExternalProduct:MedicalDisclaimer');
  });
});
