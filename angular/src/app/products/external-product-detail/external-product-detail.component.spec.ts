import { Location } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { NEVER, Observable, of, throwError } from 'rxjs';
import {
  ExternalProductLookupResultDto,
  ExternalProductLookupService,
  ExternalProductLookupStatus,
} from '../../proxy/external-products';
import { ExternalProductDetailComponent } from './external-product-detail.component';

// ---------------------------------------------------------------------------
// Dobles de prueba: sin red ni servidor. El proxy generado se reemplaza por un
// mock y el pipe de localización por uno que devuelve la clave (y sus parámetros).
// ---------------------------------------------------------------------------

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return params.length ? `${key}(${params.join(',')})` : key;
  }
}

const BARCODE = '3017620422003';

const COMPLETE: ExternalProductLookupResultDto = {
  status: ExternalProductLookupStatus.Found,
  barcode: BARCODE,
  name: 'Nutella',
  brand: 'Ferrero',
  imageUrl: 'https://images.openfoodfacts.org/front.jpg',
  categories: ['Desayunos', 'Untables dulces'],
  ingredientsText: 'Azúcar, aceite de palma, avellanas',
  allergenTags: ['en:milk', 'en:kiwi-fruit'],
  nutriScore: 'e',
  novaGroup: 4,
  missingFields: [],
};

// RF-09: el proveedor no informó ningún dato.
const EMPTY_PRODUCT: ExternalProductLookupResultDto = {
  status: ExternalProductLookupStatus.Found,
  barcode: BARCODE,
  name: null,
  brand: null,
  imageUrl: null,
  categories: null,
  ingredientsText: null,
  allergenTags: null,
  nutriScore: null,
  novaGroup: null,
  missingFields: [
    'Name',
    'Brand',
    'ImageUrl',
    'Categories',
    'IngredientsText',
    'AllergenTags',
    'NutriScore',
    'NovaGroup',
  ],
};

function withStatus(status: ExternalProductLookupStatus): ExternalProductLookupResultDto {
  return { status, barcode: BARCODE, missingFields: [] };
}

describe('ExternalProductDetailComponent', () => {
  let fixture: ComponentFixture<ExternalProductDetailComponent>;
  let component: ExternalProductDetailComponent;
  let service: { getByBarcode: ReturnType<typeof vi.fn> };
  let location: { back: ReturnType<typeof vi.fn> };

  async function create(
    getByBarcode: () => Observable<ExternalProductLookupResultDto>,
    barcode = BARCODE,
  ) {
    service = { getByBarcode: vi.fn(getByBarcode) };
    location = { back: vi.fn() };

    TestBed.configureTestingModule({
      imports: [ExternalProductDetailComponent],
      providers: [
        { provide: ExternalProductLookupService, useValue: service },
        { provide: Location, useValue: location },
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ barcode })) } },
      ],
    });
    TestBed.overrideComponent(ExternalProductDetailComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(ExternalProductDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function text(selector: string): string {
    return query(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  // -------------------------------------------------------------------------
  // Carga y datos
  // -------------------------------------------------------------------------

  it('muestra el estado de carga mientras la respuesta está pendiente', async () => {
    await create(() => NEVER);

    expect(component.state()).toBe('loading');
    expect(query('detail-loading')).not.toBeNull();
    expect(query('detail-found')).toBeNull();
  });

  it('consulta con el proxy el código de la URL y maneja el error en la pantalla', async () => {
    await create(() => of(COMPLETE));

    expect(service.getByBarcode).toHaveBeenCalledWith({ barcode: BARCODE }, { skipHandleError: true });
  });

  it('muestra todos los datos del producto completo', async () => {
    await create(() => of(COMPLETE));

    expect(component.state()).toBe('found');
    expect(text('detail-name')).toBe('Nutella');
    expect(text('detail-brand')).toBe('Ferrero');
    expect(text('detail-barcode')).toBe(BARCODE);
    expect(text('detail-categories')).toBe('Desayunos, Untables dulces');
    expect(text('detail-ingredients')).toBe('Azúcar, aceite de palma, avellanas');
    expect(text('detail-nutriscore')).toBe('E');
    expect(text('detail-nova')).toBe('4');
    expect((query('detail-image') as HTMLImageElement).src).toBe('https://images.openfoodfacts.org/front.jpg');
  });

  it('muestra los alérgenos conocidos localizados y los desconocidos legibles, sin el prefijo en:', async () => {
    await create(() => of(COMPLETE));

    const allergens = Array.from(
      fixture.nativeElement.querySelectorAll('[data-test="detail-allergen"]') as NodeListOf<HTMLElement>,
    ).map(e => e.textContent?.trim());

    expect(allergens).toEqual(['::Allergen:milk', 'kiwi fruit']);
  });

  it('con lista de alérgenos vacía informa que no se detectaron alérgenos', async () => {
    await create(() => of({ ...COMPLETE, allergenTags: [] }));

    expect(query('detail-no-allergens')).not.toBeNull();
    expect(text('detail-allergens')).toContain('::ExternalProduct:NoAllergensDetected');
  });

  it('muestra "No disponible" en cada dato faltante, sin inventar valores (RF-09)', async () => {
    await create(() => of(EMPTY_PRODUCT));

    expect(component.state()).toBe('found');
    expect(text('detail-name')).toBe('::ExternalProduct:NameNotAvailable');
    expect(query('detail-no-image')).not.toBeNull();
    expect(query('detail-image')).toBeNull();
    for (const selector of [
      'detail-brand',
      'detail-categories',
      'detail-ingredients',
      'detail-allergens',
      'detail-nutriscore',
      'detail-nova',
    ]) {
      expect(text(selector)).toBe('::ExternalProduct:NotAvailable');
    }
  });

  it('muestra la fuente de los datos y el aviso de que no es consejo médico', async () => {
    await create(() => of(COMPLETE));

    expect(text('detail-legend')).toContain('::ExternalProduct:SourceLegend');
    expect(text('detail-legend')).toContain('::ExternalProduct:MedicalDisclaimer');
  });

  it('deja los contenedores para las acciones (Frente 2) y la advertencia (Frente 3)', async () => {
    await create(() => of(COMPLETE));

    expect(query('detail-actions-slot')).not.toBeNull();
    expect(query('detail-warning-slot')).not.toBeNull();
  });

  // -------------------------------------------------------------------------
  // Estados sin producto
  // -------------------------------------------------------------------------

  it('muestra "no encontrado" con el código buscado', async () => {
    await create(() => of(withStatus(ExternalProductLookupStatus.NotFound)));

    expect(component.state()).toBe('notFound');
    expect(text('detail-not-found')).toBe(`::ExternalProduct:NotFound(${BARCODE})`);
    expect(query('detail-found')).toBeNull();
  });

  it('muestra el límite de solicitudes con opción de reintentar', async () => {
    await create(() => of(withStatus(ExternalProductLookupStatus.RateLimited)));

    expect(component.state()).toBe('rateLimited');
    expect(text('detail-rate-limited')).toContain('::ExternalProduct:RateLimited');
    expect(query('detail-retry')).not.toBeNull();
  });

  it('muestra proveedor no disponible y al reintentar vuelve a consultar y muestra los datos', async () => {
    await create(() => of(withStatus(ExternalProductLookupStatus.Unavailable)));
    expect(component.state()).toBe('unavailable');

    service.getByBarcode.mockImplementation(() => of(COMPLETE));
    query('detail-retry')!.click();
    fixture.detectChanges();

    expect(service.getByBarcode).toHaveBeenCalledTimes(2);
    expect(component.state()).toBe('found');
    expect(text('detail-name')).toBe('Nutella');
  });

  it('si falla la comunicación con el servidor muestra el error con Reintentar', async () => {
    await create(() => throwError(() => ({ status: 0 })));

    expect(component.state()).toBe('error');
    expect(text('detail-error')).toContain('::ExternalProduct:LoadError');
    expect(query('detail-retry')).not.toBeNull();
  });

  it('con un código inválido en la URL avisa y NO llama al servidor', async () => {
    await create(() => of(COMPLETE), 'abc123');

    expect(component.state()).toBe('invalid');
    expect(text('detail-invalid')).toBe('::ExternalProduct:InvalidBarcode(abc123)');
    expect(service.getByBarcode).not.toHaveBeenCalled();
  });

  it('el botón Volver regresa a la pantalla anterior', async () => {
    await create(() => of(COMPLETE));

    query('detail-back')!.click();

    expect(location.back).toHaveBeenCalled();
  });
});
