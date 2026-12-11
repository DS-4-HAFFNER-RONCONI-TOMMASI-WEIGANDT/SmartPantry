import { Location } from '@angular/common';
import { Component, Pipe, PipeTransform, input, output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { NEVER, Observable, of, throwError } from 'rxjs';
import {
  ExternalProductLookupResultDto,
  ExternalProductLookupService,
  ExternalProductLookupStatus,
} from '../../proxy/external-products';
import { PreferenceCheckStatus, PreferenceWarningDto } from '../../proxy/preferences';
import { ProductService, SaveExternalProductResultDto } from '../../proxy/products';
import { PreferenceWarningComponent } from '../../shared/preference-warning/preference-warning.component';
import { AddToPantryComponent, AddToPantryResult } from '../add-to-pantry/add-to-pantry.component';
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

/**
 * Doble del modal "Agregar a mi despensa": solo recibe sus entradas. El modal real
 * se prueba en add-to-pantry.component.spec.ts.
 */
@Component({ selector: 'app-add-to-pantry', template: '<div data-test="fake-add-modal"></div>' })
class FakeAddToPantryComponent {
  barcode = input('');
  productId = input<string | null>(null);
  productName = input('');
  added = output<AddToPantryResult>();
  closed = output<void>();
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

/** RF-12: advertencias de ejemplo (las calcula el servidor). */
const MATCH_MILK: PreferenceWarningDto = {
  status: PreferenceCheckStatus.Match,
  matchedAllergens: ['en:milk'],
  matchedIngredients: [],
  showAlerts: true,
};
const NOT_VERIFIABLE: PreferenceWarningDto = {
  status: PreferenceCheckStatus.NotVerifiable,
  matchedAllergens: [],
  matchedIngredients: [],
  showAlerts: true,
};

function withStatus(status: ExternalProductLookupStatus): ExternalProductLookupResultDto {
  return { status, barcode: BARCODE, missingFields: [] };
}

/** Respuesta de saveFromExternal con el producto guardado. */
function saved(alreadyExisted: boolean): SaveExternalProductResultDto {
  return {
    status: ExternalProductLookupStatus.Found,
    product: { id: 'product-1', barcode: BARCODE, name: 'Nutella' },
    alreadyExisted,
  };
}

describe('ExternalProductDetailComponent', () => {
  let fixture: ComponentFixture<ExternalProductDetailComponent>;
  let component: ExternalProductDetailComponent;
  let service: { getByBarcode: ReturnType<typeof vi.fn> };
  let location: { back: ReturnType<typeof vi.fn> };
  let productService: { saveFromExternal: ReturnType<typeof vi.fn> };
  let toaster: {
    success: ReturnType<typeof vi.fn>;
    info: ReturnType<typeof vi.fn>;
    warn: ReturnType<typeof vi.fn>;
  };

  async function create(
    getByBarcode: () => Observable<ExternalProductLookupResultDto>,
    barcode = BARCODE,
  ) {
    service = { getByBarcode: vi.fn(getByBarcode) };
    location = { back: vi.fn() };
    productService = { saveFromExternal: vi.fn(() => of(saved(false))) };
    toaster = { success: vi.fn(), info: vi.fn(), warn: vi.fn() };

    TestBed.configureTestingModule({
      imports: [ExternalProductDetailComponent],
      providers: [
        // Router de prueba para el enlace "Ver Mi despensa" (routerLink).
        provideRouter([]),
        { provide: ExternalProductLookupService, useValue: service },
        { provide: ProductService, useValue: productService },
        { provide: ToasterService, useValue: toaster },
        { provide: Location, useValue: location },
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ barcode })) } },
      ],
    });
    TestBed.overrideComponent(ExternalProductDetailComponent, {
      remove: { imports: [LocalizationPipe, AddToPantryComponent] },
      add: { imports: [FakeLocalizationPipe, FakeAddToPantryComponent] },
    });
    // La advertencia (RF-12) es el componente real, con el mismo pipe de prueba.
    TestBed.overrideComponent(PreferenceWarningComponent, {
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

  it('tiene los contenedores de las acciones (RF-08 / RF-10) y de la advertencia por preferencias (RF-12)', async () => {
    await create(() => of(COMPLETE));

    expect(query('detail-actions-slot')).not.toBeNull();
    expect(query('detail-warning-slot')).not.toBeNull();
  });

  // -------------------------------------------------------------------------
  // Advertencia por preferencias (RF-12 / HU-04)
  // -------------------------------------------------------------------------

  it('muestra en su contenedor la advertencia de la consulta', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: MATCH_MILK }));

    const slot = query('detail-warning-slot')!;
    expect(slot.querySelector('[data-test="preference-warning-match"]')?.textContent).toContain('::Allergen:milk');
    expect(slot.querySelector('[data-test="preference-warning-disclaimer"]')).not.toBeNull();
  });

  it('muestra "no se puede verificar" cuando el producto no tiene datos', async () => {
    await create(() => of({ ...EMPTY_PRODUCT, preferenceWarning: NOT_VERIFIABLE }));

    expect(query('preference-warning-not-verifiable')).not.toBeNull();
    expect(query('preference-warning-no-match')).toBeNull();
  });

  it('deja el contenedor vacío si el usuario apagó las alertas', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: { ...MATCH_MILK, showAlerts: false } }));

    expect(query('detail-warning-slot')!.children.length).toBe(0);
  });

  it('deja el contenedor vacío si la consulta no trae advertencia', async () => {
    await create(() => of(COMPLETE));

    expect(query('detail-warning-slot')!.children.length).toBe(0);
  });

  it('después de guardar muestra la advertencia calculada con los datos guardados', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: MATCH_MILK }));
    productService.saveFromExternal.mockImplementation(() =>
      of({ ...saved(false), preferenceWarning: NOT_VERIFIABLE }),
    );

    query('detail-save')!.click();
    fixture.detectChanges();

    expect(component.preferenceWarning()).toEqual(NOT_VERIFIABLE);
    expect(query('preference-warning-not-verifiable')).not.toBeNull();
    expect(query('preference-warning-match')).toBeNull();
  });

  it('si no se pudo guardar conserva la advertencia de la consulta', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: MATCH_MILK }));
    productService.saveFromExternal.mockImplementation(() =>
      of({ status: ExternalProductLookupStatus.Unavailable, product: null, alreadyExisted: false }),
    );

    query('detail-save')!.click();
    fixture.detectChanges();

    expect(component.preferenceWarning()).toEqual(MATCH_MILK);
  });

  it('después de agregar a la despensa muestra la advertencia del ítem agregado', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: MATCH_MILK }));

    component.onAddedToPantry({ productId: 'product-1', item: { id: 'item-1', preferenceWarning: NOT_VERIFIABLE } });
    fixture.detectChanges();

    expect(query('preference-warning-not-verifiable')).not.toBeNull();
  });

  it('al reintentar la consulta limpia la advertencia anterior hasta tener la nueva', async () => {
    await create(() => of({ ...COMPLETE, preferenceWarning: MATCH_MILK }));
    service.getByBarcode.mockImplementation(() => NEVER);

    component.retry();
    fixture.detectChanges();

    expect(component.preferenceWarning()).toBeNull();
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
  // -------------------------------------------------------------------------
  // Guardar y agregar a mi despensa (RF-08 / RF-10)
  // -------------------------------------------------------------------------

  it('muestra los botones Guardar y Agregar dentro del contenedor de acciones', async () => {
    await create(() => of(COMPLETE));

    const actions = query('detail-actions-slot')!;
    expect(actions.querySelector('[data-test="detail-save"]')).not.toBeNull();
    expect(actions.querySelector('[data-test="detail-add-to-pantry"]')).not.toBeNull();
    // Los botones no van en el contenedor de la advertencia por preferencias (RF-12).
    expect(query('detail-warning-slot')!.querySelector('[data-test="detail-save"]')).toBeNull();
  });

  it('guarda un producto nuevo con el código de la URL y avisa "Producto guardado"', async () => {
    await create(() => of(COMPLETE));

    query('detail-save')!.click();
    fixture.detectChanges();

    expect(productService.saveFromExternal).toHaveBeenCalledWith({ barcode: BARCODE });
    expect(toaster.success).toHaveBeenCalledWith('::ProductSave:Saved');
    expect(component.savedProductId()).toBe('product-1');
  });

  it('si el producto ya estaba guardado avisa "Ya estaba guardado"', async () => {
    await create(() => of(COMPLETE));
    productService.saveFromExternal.mockImplementation(() => of(saved(true)));

    query('detail-save')!.click();
    fixture.detectChanges();

    expect(toaster.info).toHaveBeenCalledWith('::ProductSave:AlreadySaved');
    expect(toaster.success).not.toHaveBeenCalled();
    expect(component.savedProductId()).toBe('product-1');
  });

  it('si el proveedor no lo devuelve avisa el motivo y no queda guardado', async () => {
    await create(() => of(COMPLETE));
    productService.saveFromExternal.mockImplementation(() =>
      of({ status: ExternalProductLookupStatus.RateLimited, product: null, alreadyExisted: false }),
    );

    query('detail-save')!.click();
    fixture.detectChanges();

    expect(toaster.warn).toHaveBeenCalledWith('::ProductSave:RateLimited');
    expect(component.savedProductId()).toBeNull();
  });

  it('deshabilita los botones mientras guarda', async () => {
    await create(() => of(COMPLETE));
    productService.saveFromExternal.mockImplementation(() => NEVER);

    query('detail-save')!.click();
    fixture.detectChanges();

    expect((query('detail-save') as HTMLButtonElement).disabled).toBe(true);
    expect((query('detail-add-to-pantry') as HTMLButtonElement).disabled).toBe(true);
  });

  it('si falla la comunicación al guardar, vuelve a habilitar el botón', async () => {
    await create(() => of(COMPLETE));
    productService.saveFromExternal.mockImplementation(() => throwError(() => ({ status: 500 })));

    query('detail-save')!.click();
    fixture.detectChanges();

    expect((query('detail-save') as HTMLButtonElement).disabled).toBe(false);
    expect(component.savedProductId()).toBeNull();
  });

  it('"Agregar a mi despensa" abre el modal con el código, el id guardado y el nombre', async () => {
    await create(() => of(COMPLETE));
    query('detail-save')!.click();
    fixture.detectChanges();

    query('detail-add-to-pantry')!.click();
    fixture.detectChanges();

    const modal = fixture.debugElement.query(m => m.componentInstance instanceof FakeAddToPantryComponent);
    const fake = modal.componentInstance as FakeAddToPantryComponent;
    expect(fake.barcode()).toBe(BARCODE);
    expect(fake.productId()).toBe('product-1');
    expect(fake.productName()).toBe('Nutella');
  });

  it('sin nombre del proveedor el modal usa el código como título (no inventa un nombre)', async () => {
    await create(() => of(EMPTY_PRODUCT));

    component.openAddToPantry();
    fixture.detectChanges();

    const modal = fixture.debugElement.query(m => m.componentInstance instanceof FakeAddToPantryComponent);
    expect((modal.componentInstance as FakeAddToPantryComponent).productName()).toBe(BARCODE);
  });

  it('después de agregar muestra el acceso a Mi despensa y recuerda el producto guardado', async () => {
    await create(() => of(COMPLETE));
    component.openAddToPantry();
    fixture.detectChanges();
    expect(query('detail-go-to-pantry')).toBeNull();

    component.onAddedToPantry({ productId: 'product-9', item: { id: 'item-1' } });
    component.isAddModalOpen.set(false);
    fixture.detectChanges();

    expect(query('detail-go-to-pantry')?.getAttribute('href')).toBe('/pantry');
    expect(component.savedProductId()).toBe('product-9');
    expect(query('fake-add-modal')).toBeNull();
  });
});
