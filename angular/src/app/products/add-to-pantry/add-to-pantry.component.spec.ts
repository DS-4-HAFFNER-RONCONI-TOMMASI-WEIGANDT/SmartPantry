import { NgTemplateOutlet } from '@angular/common';
import {
  Component,
  Directive,
  Pipe,
  PipeTransform,
  TemplateRef,
  contentChild,
  input,
  model,
} from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LocalizationPipe } from '@abp/ng.core';
import {
  ButtonComponent,
  ModalCloseDirective,
  ModalComponent,
  ToasterService,
} from '@abp/ng.theme.shared';
import { NEVER, of, throwError } from 'rxjs';
import { ExternalProductLookupStatus } from '../../proxy/external-products';
import { PantryItemDto, PantryItemService, PantryItemStatus } from '../../proxy/pantry-items';
import { ProductService } from '../../proxy/products';
import { AddToPantryComponent, AddToPantryResult } from './add-to-pantry.component';

// ---------------------------------------------------------------------------
// Dobles de prueba: sin red ni servidor. Los proxies generados se reemplazan por
// mocks y los componentes visuales de ABP por versiones mínimas (como en
// pantry.component.spec.ts).
// ---------------------------------------------------------------------------

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return params.length ? `${key}(${params.join(',')})` : key;
  }
}

@Component({
  selector: 'abp-modal',
  imports: [NgTemplateOutlet],
  template: `
    @if (visible()) {
      <div data-test="modal">
        <ng-container [ngTemplateOutlet]="header() ?? null" />
        <ng-container [ngTemplateOutlet]="body() ?? null" />
        <ng-container [ngTemplateOutlet]="footer() ?? null" />
      </div>
    }
  `,
})
class FakeModalComponent {
  visible = model(false);
  busy = input(false);
  header = contentChild<TemplateRef<unknown>>('abpHeader');
  body = contentChild<TemplateRef<unknown>>('abpBody');
  footer = contentChild<TemplateRef<unknown>>('abpFooter');
}

@Component({
  selector: 'abp-button',
  template: `
    <button data-test="add-submit" [attr.type]="buttonType()" [disabled]="disabled() || loading()">
      <ng-content />
    </button>
  `,
})
class FakeButtonComponent {
  iconClass = input('');
  buttonType = input('button');
  formName = input<string | undefined>(undefined);
  loading = input(false);
  disabled = input(false);
}

@Directive({ selector: '[abpClose]' })
class FakeModalCloseDirective {}

const BARCODE = '3017620422003';

const CREATED: PantryItemDto = {
  id: 'item-1',
  productId: 'product-1',
  productName: 'Nutella',
  quantity: 2,
  unit: 'u',
  expirationDate: '2026-12-20',
  status: PantryItemStatus.Active,
};

describe('AddToPantryComponent', () => {
  let fixture: ComponentFixture<AddToPantryComponent>;
  let component: AddToPantryComponent;
  let productService: { saveFromExternal: ReturnType<typeof vi.fn> };
  let pantryItemService: { create: ReturnType<typeof vi.fn> };
  let toaster: { success: ReturnType<typeof vi.fn>; warn: ReturnType<typeof vi.fn> };
  let added: AddToPantryResult[];
  let closedCount: number;

  async function create(productId: string | null) {
    productService = {
      saveFromExternal: vi.fn(() =>
        of({
          status: ExternalProductLookupStatus.Found,
          product: { id: 'product-1', barcode: BARCODE, name: 'Nutella' },
          alreadyExisted: false,
        }),
      ),
    };
    pantryItemService = { create: vi.fn(() => of(CREATED)) };
    toaster = { success: vi.fn(), warn: vi.fn() };
    added = [];
    closedCount = 0;

    TestBed.configureTestingModule({
      imports: [AddToPantryComponent],
      providers: [
        { provide: ProductService, useValue: productService },
        { provide: PantryItemService, useValue: pantryItemService },
        { provide: ToasterService, useValue: toaster },
      ],
    });
    TestBed.overrideComponent(AddToPantryComponent, {
      remove: { imports: [LocalizationPipe, ModalComponent, ButtonComponent, ModalCloseDirective] },
      add: {
        imports: [FakeLocalizationPipe, FakeModalComponent, FakeButtonComponent, FakeModalCloseDirective],
      },
    });

    fixture = TestBed.createComponent(AddToPantryComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('barcode', BARCODE);
    fixture.componentRef.setInput('productId', productId);
    fixture.componentRef.setInput('productName', 'Nutella');
    component.added.subscribe(result => added.push(result));
    component.closed.subscribe(() => closedCount++);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function setInput(id: string, value: string): void {
    const input = fixture.nativeElement.querySelector(`#${id}`) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }

  it('se abre con el nombre del producto en el título y el formulario vacío', async () => {
    await create('product-1');

    expect(query('modal')).not.toBeNull();
    expect(query('add-title')?.textContent?.trim()).toBe('::AddToPantry:Title(Nutella)');
    expect(component.form.getRawValue()).toEqual({ quantity: null, unit: '', expirationDate: '' });
  });

  // -------------------------------------------------------------------------
  // Datos válidos
  // -------------------------------------------------------------------------

  it('con el producto ya guardado crea el ítem sin volver a guardarlo', async () => {
    await create('product-1');

    setInput('add-quantity', '2');
    setInput('add-unit', '  u ');
    component.form.controls.expirationDate.setValue('2026-12-20');
    component.add();
    fixture.detectChanges();

    expect(productService.saveFromExternal).not.toHaveBeenCalled();
    expect(pantryItemService.create).toHaveBeenCalledWith({
      productId: 'product-1',
      quantity: 2,
      unit: 'u',
      expirationDate: '2026-12-20',
    });
    expect(toaster.success).toHaveBeenCalledWith('::AddToPantry:Added');
    expect(added).toEqual([{ productId: 'product-1', item: CREATED }]);
    expect(closedCount).toBe(1);
  });

  it('sin producto guardado, primero lo guarda y después crea el ítem con ese id', async () => {
    await create(null);

    component.add();
    fixture.detectChanges();

    expect(productService.saveFromExternal).toHaveBeenCalledWith({ barcode: BARCODE });
    expect(pantryItemService.create).toHaveBeenCalledWith({
      productId: 'product-1',
      quantity: undefined, // vacíos = dato no disponible (RF-09)
      unit: undefined,
      expirationDate: undefined,
    });
    expect(added[0].productId).toBe('product-1');
  });

  it('si el producto no se pudo guardar avisa el motivo, no crea el ítem y queda abierto', async () => {
    await create(null);
    productService.saveFromExternal.mockImplementation(() =>
      of({ status: ExternalProductLookupStatus.NotFound, product: null, alreadyExisted: false }),
    );

    component.add();
    fixture.detectChanges();

    expect(toaster.warn).toHaveBeenCalledWith('::ProductSave:NotFound');
    expect(pantryItemService.create).not.toHaveBeenCalled();
    expect(component.saving()).toBe(false);
    expect(query('modal')).not.toBeNull();
    expect(closedCount).toBe(0);
  });

  // -------------------------------------------------------------------------
  // Validación (mismas reglas que Mi despensa)
  // -------------------------------------------------------------------------

  it('con cantidad negativa muestra el mensaje y NO llama al servidor', async () => {
    await create(null);

    setInput('add-quantity', '-1');
    component.add();
    fixture.detectChanges();

    expect(query('add-error-quantity-min')?.textContent?.trim()).toBe('::Pantry:Validation:QuantityNonNegative');
    expect((query('add-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(productService.saveFromExternal).not.toHaveBeenCalled();
    expect(pantryItemService.create).not.toHaveBeenCalled();
  });

  it('con una unidad demasiado larga muestra el mensaje y NO llama al servidor', async () => {
    await create('product-1');

    setInput('add-unit', 'x'.repeat(21));
    component.add();
    fixture.detectChanges();

    expect(query('add-error-unit-maxlength')).not.toBeNull();
    expect(pantryItemService.create).not.toHaveBeenCalled();
  });

  it('con fecha fuera de rango muestra el mensaje y NO llama al servidor', async () => {
    await create('product-1');

    component.form.controls.expirationDate.setValue('1999-12-31');
    component.form.controls.expirationDate.markAsDirty();
    component.add();
    fixture.detectChanges();

    expect(query('add-error-expiration-date')?.textContent?.trim()).toBe('::Pantry:Validation:InvalidDate');
    expect(pantryItemService.create).not.toHaveBeenCalled();
  });

  // -------------------------------------------------------------------------
  // Rechazo del servidor, guardado en curso y cancelación
  // -------------------------------------------------------------------------

  it('si el servidor rechaza, el modal sigue abierto con lo ingresado', async () => {
    await create('product-1');
    pantryItemService.create.mockImplementation(() => throwError(() => ({ status: 400 })));

    setInput('add-quantity', '7');
    setInput('add-unit', 'kg');
    component.add();
    fixture.detectChanges();

    expect(query('modal')).not.toBeNull();
    expect(component.form.getRawValue()).toEqual({ quantity: 7, unit: 'kg', expirationDate: '' });
    expect(component.saving()).toBe(false);
    expect(added).toEqual([]);
    expect(closedCount).toBe(0);
  });

  it('mientras guarda deshabilita Agregar y no envía dos veces', async () => {
    await create('product-1');
    pantryItemService.create.mockImplementation(() => NEVER);

    component.add();
    component.add();
    fixture.detectChanges();

    expect((query('add-submit') as HTMLButtonElement).disabled).toBe(true);
    expect(pantryItemService.create).toHaveBeenCalledTimes(1);
  });

  it('al cerrar sin agregar avisa "closed" y NO llama al servidor', async () => {
    await create('product-1');

    component.onVisibleChange(false);
    fixture.detectChanges();

    expect(closedCount).toBe(1);
    expect(query('modal')).toBeNull();
    expect(productService.saveFromExternal).not.toHaveBeenCalled();
    expect(pantryItemService.create).not.toHaveBeenCalled();
  });
});
