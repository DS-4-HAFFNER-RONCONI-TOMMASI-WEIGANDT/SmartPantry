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
import { NgTemplateOutlet } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  LIST_QUERY_DEBOUNCE_TIME,
  ListResultDto,
  LocalizationPipe,
  PagedResultDto,
} from '@abp/ng.core';
import {
  ButtonComponent,
  Confirmation,
  ConfirmationService,
  ModalCloseDirective,
  ModalComponent,
  ToasterService,
} from '@abp/ng.theme.shared';
import { NEVER, Observable, of, throwError } from 'rxjs';
import {
  PantryItemDto,
  PantryItemExpirationState,
  PantryItemService,
  PantryItemStatus,
  PantryWarningDto,
  PantryWarningService,
  PantryWarningType,
} from '../proxy/pantry-items';
import { provideRouter } from '@angular/router';
import { PreferenceCheckStatus, PreferenceWarningDto } from '../proxy/preferences';
import { PreferenceWarningComponent } from '../shared/preference-warning/preference-warning.component';
import { PantryComponent } from './pantry.component';
import { expirationDateValidator, isValidIsoDate } from './pantry-item.validators';

// ---------------------------------------------------------------------------
// Dobles de prueba: sin red ni servidor. El proxy generado se reemplaza por un
// mock y los componentes visuales de ABP por versiones mínimas.
// ---------------------------------------------------------------------------

/** Devuelve la clave tal cual (más sus parámetros), para comprobar qué texto se usa. */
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
    <button
      data-test="save"
      [attr.type]="buttonType()"
      [attr.form]="formName()"
      [disabled]="disabled() || loading()"
    >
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

type PantryItemServiceMock = {
  getList: ReturnType<typeof vi.fn>;
  update: ReturnType<typeof vi.fn>;
  updateNote: ReturnType<typeof vi.fn>;
  markAsConsumed: ReturnType<typeof vi.fn>;
  delete: ReturnType<typeof vi.fn>;
};

type PantryWarningServiceMock = {
  getMyActiveList: ReturnType<typeof vi.fn>;
};

function warningsOf(items: PantryWarningDto[]): Observable<ListResultDto<PantryWarningDto>> {
  return of({ items });
}

function page(items: PantryItemDto[]): Observable<PagedResultDto<PantryItemDto>> {
  return of({ items, totalCount: items.length });
}

const MILK: PantryItemDto = {
  id: 'item-1',
  productName: 'Leche',
  productBrand: 'Marca A',
  quantity: 2,
  unit: 'l',
  expirationDate: '2026-11-20',
  status: PantryItemStatus.Active,
};

// RF-09: sin cantidad, sin unidad y sin fecha.
const RICE: PantryItemDto = {
  id: 'item-2',
  productName: 'Arroz',
  status: PantryItemStatus.Active,
};

describe('PantryComponent', () => {
  let fixture: ComponentFixture<PantryComponent>;
  let component: PantryComponent;
  let service: PantryItemServiceMock;
  let warningService: PantryWarningServiceMock;
  let confirmation: { warn: ReturnType<typeof vi.fn> };
  let toaster: { success: ReturnType<typeof vi.fn> };

  async function create(
    getList: () => Observable<PagedResultDto<PantryItemDto>>,
    getWarnings: () => Observable<ListResultDto<PantryWarningDto>> = () => warningsOf([]),
  ) {
    warningService = { getMyActiveList: vi.fn(getWarnings) };
    service = {
      getList: vi.fn(getList),
      update: vi.fn(() => of(MILK)),
      updateNote: vi.fn(() => of(MILK)),
      markAsConsumed: vi.fn(() => of({ ...MILK, status: PantryItemStatus.Consumed })),
      delete: vi.fn(() => of(undefined)),
    };
    confirmation = { warn: vi.fn(() => of(Confirmation.Status.reject)) };
    toaster = { success: vi.fn() };

    TestBed.configureTestingModule({
      imports: [PantryComponent],
      providers: [
        // Router de prueba para el enlace a Mis preferencias (RF-12).
        provideRouter([]),
        { provide: PantryItemService, useValue: service },
        { provide: PantryWarningService, useValue: warningService },
        { provide: ConfirmationService, useValue: confirmation },
        { provide: ToasterService, useValue: toaster },
        // Sin espera entre cambios de página y petición: la prueba es sincrónica.
        { provide: LIST_QUERY_DEBOUNCE_TIME, useValue: 0 },
      ],
    });
    TestBed.overrideComponent(PantryComponent, {
      remove: { imports: [LocalizationPipe, ModalComponent, ButtonComponent, ModalCloseDirective] },
      add: {
        imports: [FakeLocalizationPipe, FakeModalComponent, FakeButtonComponent, FakeModalCloseDirective],
      },
    });
    // La advertencia por preferencias (RF-12) es el componente real, con el mismo pipe de prueba.
    TestBed.overrideComponent(PreferenceWarningComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(PantryComponent);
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

  function setInput(id: string, value: string): void {
    const input = fixture.nativeElement.querySelector(`#${id}`) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }

  // -------------------------------------------------------------------------
  // Cuatro estados
  // -------------------------------------------------------------------------

  it('muestra el estado de carga y NO la lista vacía mientras la respuesta está pendiente', async () => {
    await create(() => NEVER);

    expect(component.state()).toBe('loading');
    expect(query('pantry-loading')).not.toBeNull();
    expect(query('pantry-empty')).toBeNull();
    expect(query('pantry-error')).toBeNull();
  });

  it('muestra el estado de error con opción de reintentar', async () => {
    await create(() => throwError(() => ({ status: 0 })));

    expect(component.state()).toBe('error');
    expect(query('pantry-error')?.textContent).toContain('::Pantry:LoadError');
    expect(query('pantry-retry')).not.toBeNull();
    expect(query('pantry-empty')).toBeNull();
  });

  it('al reintentar vuelve a pedir la lista y muestra los resultados', async () => {
    await create(() => throwError(() => ({ status: 0 })));
    service.getList.mockImplementation(() => page([MILK]));

    query('pantry-retry')!.click();
    fixture.detectChanges();

    expect(service.getList).toHaveBeenCalledTimes(2);
    expect(component.state()).toBe('loaded');
    expect(queryAll('pantry-item').length).toBe(1);
  });

  it('muestra la lista vacía con un texto localizado', async () => {
    await create(() => page([]));

    expect(component.state()).toBe('empty');
    expect(query('pantry-empty')?.textContent?.trim()).toBe('::Pantry:Empty');
    expect(query('pantry-loading')).toBeNull();
  });

  it('muestra los resultados y comunica los datos faltantes sin inventar valores (RF-09)', async () => {
    await create(() => page([MILK, RICE]));

    expect(component.state()).toBe('loaded');
    const items = queryAll('pantry-item');
    expect(items.length).toBe(2);

    const names = queryAll('pantry-item-name').map(e => e.textContent?.trim());
    expect(names).toEqual(['Leche', 'Arroz']);

    const rice = items[1];
    expect(rice.querySelector('[data-test="pantry-item-quantity"]')?.textContent).toContain('::Pantry:NotAvailable');
    expect(rice.querySelector('[data-test="pantry-item-unit"]')?.textContent).toContain('::Pantry:NotAvailable');
    expect(rice.querySelector('[data-test="pantry-item-expiration"]')?.textContent).toContain('::Pantry:NotAvailable');

    const milk = items[0];
    expect(milk.querySelector('[data-test="pantry-item-quantity"]')?.textContent?.trim()).toBe('2');
    expect(milk.querySelector('[data-test="pantry-item-unit"]')?.textContent?.trim()).toBe('l');
    expect(milk.querySelector('[data-test="pantry-item-expiration"]')?.textContent).not.toContain('NotAvailable');
  });

  it('pide la lista al proxy paginada, con los activos y manejando el error en la pantalla', async () => {
    await create(() => page([MILK]));

    expect(service.getList).toHaveBeenCalledWith(
      expect.objectContaining({ skipCount: 0, maxResultCount: 10, status: PantryItemStatus.Active }),
      { skipHandleError: true },
    );
  });

  it('al elegir "Consumidos" pide el historial', async () => {
    await create(() => page([MILK]));

    component.changeFilter('consumed');
    fixture.detectChanges();

    expect(service.getList).toHaveBeenLastCalledWith(
      expect.objectContaining({ status: PantryItemStatus.Consumed }),
      { skipHandleError: true },
    );
  });

  // -------------------------------------------------------------------------
  // Edición
  // -------------------------------------------------------------------------

  it('abre el formulario con los datos precargados', async () => {
    await create(() => page([MILK]));

    query('pantry-edit')!.click();
    fixture.detectChanges();

    expect(query('modal')).not.toBeNull();
    expect(component.form.getRawValue()).toEqual({
      quantity: 2,
      unit: 'l',
      expirationDate: '2026-11-20',
    });
  });

  it('con cantidad negativa muestra el mensaje localizado y NO llama al servidor', async () => {
    await create(() => page([MILK]));
    component.edit(MILK);
    fixture.detectChanges();

    setInput('pantry-quantity', '-1');
    component.save();
    fixture.detectChanges();

    expect(query('error-quantity-min')?.textContent?.trim()).toBe('::Pantry:Validation:QuantityNonNegative');
    expect((query('save') as HTMLButtonElement).disabled).toBe(true);
    expect(service.update).not.toHaveBeenCalled();
  });

  it('con fecha fuera de rango muestra el mensaje localizado y NO llama al servidor', async () => {
    await create(() => page([MILK]));
    component.edit(MILK);
    fixture.detectChanges();

    component.form.controls.expirationDate.setValue('1999-12-31');
    component.form.controls.expirationDate.markAsDirty();
    component.save();
    fixture.detectChanges();

    expect(query('error-expiration-date')?.textContent?.trim()).toBe('::Pantry:Validation:InvalidDate');
    expect(service.update).not.toHaveBeenCalled();
  });

  it('con datos válidos guarda con el proxy, cierra el modal y actualiza la lista', async () => {
    await create(() => page([MILK]));
    component.edit(MILK);
    fixture.detectChanges();
    const callsBefore = service.getList.mock.calls.length;

    setInput('pantry-quantity', '3.5');
    setInput('pantry-unit', '  kg ');
    component.form.controls.expirationDate.setValue('');
    component.save();
    fixture.detectChanges();

    expect(service.update).toHaveBeenCalledWith('item-1', {
      quantity: 3.5,
      unit: 'kg',
      expirationDate: undefined, // vacía = dato no disponible
    });
    expect(component.isModalOpen()).toBe(false);
    expect(service.getList.mock.calls.length).toBe(callsBefore + 1);
  });

  it('si el servidor rechaza los datos, el modal sigue abierto con lo ingresado', async () => {
    await create(() => page([MILK]));
    service.update.mockImplementation(() => throwError(() => ({ status: 400 })));
    component.edit(MILK);
    fixture.detectChanges();

    setInput('pantry-quantity', '7');
    component.save();
    fixture.detectChanges();

    expect(component.isModalOpen()).toBe(true);
    expect(component.form.controls.quantity.value).toBe(7);
    expect(component.saving()).toBe(false);
  });

  it('deshabilita "Guardar" mientras la petición está en curso', async () => {
    await create(() => page([MILK]));
    service.update.mockImplementation(() => NEVER);
    component.edit(MILK);
    fixture.detectChanges();

    component.save();
    fixture.detectChanges();

    expect(component.saving()).toBe(true);
    expect((query('save') as HTMLButtonElement).disabled).toBe(true);
  });

  // -------------------------------------------------------------------------
  // Nota privada (RF-14)
  // -------------------------------------------------------------------------

  it('ofrece la nota en los ítems activos y también en los consumidos', async () => {
    await create(() => page([MILK, { ...RICE, status: PantryItemStatus.Consumed }]));

    expect(queryAll('pantry-note').length).toBe(2);
  });

  it('indica con "Con nota" solo los ítems que tienen nota y cambia el texto de la acción', async () => {
    await create(() => page([{ ...MILK, note: 'Regalo de mi tía' }, RICE]));

    const items = queryAll('pantry-item');
    expect(items[0].querySelector('[data-test="pantry-item-has-note"]')).not.toBeNull();
    expect(items[1].querySelector('[data-test="pantry-item-has-note"]')).toBeNull();
    expect(items[0].querySelector('[data-test="pantry-note"]')?.textContent).toContain('::Pantry:EditNote');
    expect(items[1].querySelector('[data-test="pantry-note"]')?.textContent).toContain('::Pantry:AddNote');
  });

  it('abre el modal de la nota con el texto actual', async () => {
    await create(() => page([{ ...MILK, note: 'Regalo de mi tía' }]));

    query('pantry-note')!.click();
    fixture.detectChanges();

    expect(component.isNoteModalOpen()).toBe(true);
    expect((fixture.nativeElement.querySelector('#pantry-note') as HTMLTextAreaElement).value).toBe(
      'Regalo de mi tía',
    );
  });

  it('guarda la nota con el proxy, cierra el modal y actualiza la lista', async () => {
    await create(() => page([MILK]));
    component.openNote(MILK);
    fixture.detectChanges();
    const callsBefore = service.getList.mock.calls.length;

    setInput('pantry-note', '  Para la torta  ');
    component.saveNote();
    fixture.detectChanges();

    expect(service.updateNote).toHaveBeenCalledWith('item-1', { note: 'Para la torta' });
    expect(component.isNoteModalOpen()).toBe(false);
    expect(toaster.success).toHaveBeenCalledWith('::Pantry:NoteSavedSuccessfully');
    expect(service.getList.mock.calls.length).toBe(callsBefore + 1);
  });

  it('con la nota vacía la borra: se envía sin valor', async () => {
    await create(() => page([{ ...MILK, note: 'Una nota' }]));
    component.openNote({ ...MILK, note: 'Una nota' });
    fixture.detectChanges();

    setInput('pantry-note', '   ');
    component.saveNote();
    fixture.detectChanges();

    expect(service.updateNote).toHaveBeenCalledWith('item-1', { note: undefined });
    expect(component.isNoteModalOpen()).toBe(false);
  });

  it('permite agregar una nota a un ítem consumido', async () => {
    const consumed = { ...MILK, status: PantryItemStatus.Consumed };
    await create(() => page([consumed]));

    query('pantry-note')!.click();
    fixture.detectChanges();
    setInput('pantry-note', 'Se usó para la torta');
    component.saveNote();

    expect(service.updateNote).toHaveBeenCalledWith('item-1', { note: 'Se usó para la torta' });
  });

  it('con una nota de más de 500 caracteres muestra el mensaje localizado y NO llama al servidor', async () => {
    await create(() => page([MILK]));
    component.openNote(MILK);
    fixture.detectChanges();

    setInput('pantry-note', 'n'.repeat(501));
    component.saveNote();
    fixture.detectChanges();

    expect(service.updateNote).not.toHaveBeenCalled();
    expect(query('error-note-maxlength')?.textContent).toContain('::Pantry:Validation:NoteMaxLength(500)');
    expect(component.isNoteModalOpen()).toBe(true);
  });

  it('acepta una nota de exactamente 500 caracteres', async () => {
    await create(() => page([MILK]));
    component.openNote(MILK);
    fixture.detectChanges();

    setInput('pantry-note', 'n'.repeat(500));
    component.saveNote();

    expect(service.updateNote).toHaveBeenCalledWith('item-1', { note: 'n'.repeat(500) });
  });

  it('si el servidor rechaza la nota, el modal sigue abierto con lo escrito', async () => {
    await create(() => page([MILK]));
    service.updateNote.mockImplementation(() => throwError(() => ({ status: 400 })));
    component.openNote(MILK);
    fixture.detectChanges();

    setInput('pantry-note', 'Mi nota');
    component.saveNote();
    fixture.detectChanges();

    expect(component.isNoteModalOpen()).toBe(true);
    expect(component.noteForm.controls.note.value).toBe('Mi nota');
    expect(component.savingNote()).toBe(false);
  });

  it('deshabilita "Guardar" mientras se guarda la nota', async () => {
    await create(() => page([MILK]));
    service.updateNote.mockImplementation(() => NEVER);
    component.openNote(MILK);
    fixture.detectChanges();

    setInput('pantry-note', 'Mi nota');
    component.saveNote();
    fixture.detectChanges();

    expect(component.savingNote()).toBe(true);
    expect((query('save') as HTMLButtonElement).disabled).toBe(true);
  });

  // -------------------------------------------------------------------------
  // Consumo y eliminación
  // -------------------------------------------------------------------------

  it('marca un ítem como consumido con el proxy y actualiza la lista', async () => {
    await create(() => page([MILK]));

    query('pantry-consume')!.click();
    fixture.detectChanges();

    expect(service.markAsConsumed).toHaveBeenCalledWith('item-1');
    expect(service.getList).toHaveBeenCalledTimes(2);
  });

  it('pide confirmación antes de eliminar y, si se cancela, NO llama al servidor', async () => {
    await create(() => page([MILK]));
    confirmation.warn.mockImplementation(() => of(Confirmation.Status.reject));

    query('pantry-delete')!.click();
    fixture.detectChanges();

    expect(confirmation.warn).toHaveBeenCalledWith(
      '::Pantry:DeleteConfirmationMessage',
      '::Pantry:DeleteConfirmationTitle',
      expect.objectContaining({ messageLocalizationParams: ['Leche'] }),
    );
    expect(service.delete).not.toHaveBeenCalled();
    expect(queryAll('pantry-item').length).toBe(1);
  });

  it('si se confirma, elimina con el proxy y actualiza la lista', async () => {
    await create(() => page([MILK]));
    confirmation.warn.mockImplementation(() => of(Confirmation.Status.confirm));
    service.getList.mockImplementation(() => page([]));

    query('pantry-delete')!.click();
    fixture.detectChanges();

    expect(service.delete).toHaveBeenCalledWith('item-1');
    expect(component.state()).toBe('empty');
  });

  it('un ítem consumido no ofrece editar ni consumir de nuevo', async () => {
    await create(() => page([{ ...MILK, status: PantryItemStatus.Consumed }]));

    expect(query('pantry-item-consumed')).not.toBeNull();
    expect(query('pantry-edit')).toBeNull();
    expect(query('pantry-consume')).toBeNull();
    expect(query('pantry-delete')).not.toBeNull();
  });
  // -------------------------------------------------------------------------
  // Vencimientos y advertencias (RF-13, HU-04, RF-15)
  // -------------------------------------------------------------------------

  it('muestra "Por vencer" o "Vencido" según el estado del ítem y nada en los demás (RF-13)', async () => {
    const expiring: PantryItemDto = {
      ...MILK,
      id: 'item-3',
      expirationState: PantryItemExpirationState.ExpiringSoon,
    };
    const expired: PantryItemDto = {
      ...MILK,
      id: 'item-4',
      expirationState: PantryItemExpirationState.Expired,
    };
    const fine: PantryItemDto = { ...MILK, expirationState: PantryItemExpirationState.Ok };
    const noDate: PantryItemDto = { ...RICE, expirationState: PantryItemExpirationState.NoDate };

    await create(() => page([expiring, expired, fine, noDate]));

    expect(queryAll('pantry-item-expiring').length).toBe(1);
    expect(queryAll('pantry-item-expired').length).toBe(1);
    expect(query('pantry-item-expiring')?.textContent).toContain('::Pantry:Expiration:ExpiringSoon');
    expect(query('pantry-item-expired')?.textContent).toContain('::Pantry:Expiration:Expired');
    // Los ítems en orden: solo el 1.º y el 2.º tienen insignia.
    const items = queryAll('pantry-item');
    expect(items[2].querySelector('.badge.bg-danger, .badge.bg-warning')).toBeNull();
    expect(items[3].querySelector('.badge.bg-danger, .badge.bg-warning')).toBeNull();
  });

  it('muestra el panel de advertencias con la cantidad y el detalle (HU-04)', async () => {
    const warnings: PantryWarningDto[] = [
      {
        id: 'w-1',
        pantryItemId: 'item-1',
        productName: 'Leche',
        type: PantryWarningType.Expiration,
        expirationDate: '2026-11-20',
        isExpired: false,
      },
      {
        id: 'w-2',
        pantryItemId: 'item-2',
        productName: 'Yogur',
        type: PantryWarningType.Expiration,
        expirationDate: '2026-11-05',
        isExpired: true,
      },
    ];

    await create(() => page([MILK]), () => warningsOf(warnings));

    expect(query('pantry-warnings')).not.toBeNull();
    expect(query('pantry-warnings-title')?.textContent).toContain('::Pantry:Warnings:Title(2)');

    const rows = queryAll('pantry-warning');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Leche');
    expect(rows[0].textContent).toContain('::Pantry:Warnings:ExpiringSoon');
    expect(rows[1].textContent).toContain('Yogur');
    expect(rows[1].textContent).toContain('::Pantry:Warnings:Expired');
  });

  it('no muestra el panel cuando no hay advertencias', async () => {
    await create(() => page([MILK]));

    expect(query('pantry-warnings')).toBeNull();
  });

  it('si falla la carga de advertencias, oculta el panel y la lista sigue funcionando', async () => {
    await create(() => page([MILK]), () => throwError(() => ({ status: 500 })));

    expect(query('pantry-warnings')).toBeNull();
    expect(component.state()).toBe('loaded');
    expect(queryAll('pantry-item').length).toBe(1);
  });

  it('pide las advertencias al proxy manejando el error en la pantalla', async () => {
    await create(() => page([MILK]));

    expect(warningService.getMyActiveList).toHaveBeenCalledWith({ skipHandleError: true });
  });

  it('al marcar un ítem como consumido vuelve a pedir las advertencias', async () => {
    await create(() => page([MILK]));

    query('pantry-consume')!.click();
    fixture.detectChanges();

    expect(warningService.getMyActiveList).toHaveBeenCalledTimes(2);
  });

  // -------------------------------------------------------------------------
  // Advertencias por preferencias (RF-12 / HU-04)
  // -------------------------------------------------------------------------

  function withWarning(
    item: PantryItemDto,
    status: PreferenceCheckStatus,
    changes: Partial<PreferenceWarningDto> = {},
  ): PantryItemDto {
    return {
      ...item,
      preferenceWarning: { status, matchedAllergens: [], matchedIngredients: [], showAlerts: true, ...changes },
    };
  }

  it('muestra "Contiene" en la fila con coincidencias y nada en la fila sin coincidencias', async () => {
    await create(() =>
      page([
        withWarning(MILK, PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'] }),
        withWarning(RICE, PreferenceCheckStatus.NoMatch),
      ]),
    );

    const rows = queryAll('pantry-item');
    expect(rows[0].querySelector('[data-test="preference-warning-match"]')?.textContent).toContain('::Allergen:milk');
    // NoMatch no es una alerta: la fila no muestra nada (y nunca significa "seguro").
    expect(rows[1].querySelector('[data-test="preference-warning"]')).toBeNull();
  });

  it('muestra "No se puede verificar" en la fila sin datos del producto', async () => {
    await create(() => page([withWarning(RICE, PreferenceCheckStatus.NotVerifiable)]));

    expect(queryAll('pantry-item')[0].querySelector('[data-test="preference-warning-not-verifiable"]')).not.toBeNull();
  });

  it('muestra el aviso de diagnóstico una sola vez arriba de la lista y no en cada fila', async () => {
    await create(() =>
      page([
        withWarning(MILK, PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'] }),
        withWarning(RICE, PreferenceCheckStatus.NotVerifiable),
      ]),
    );

    expect(queryAll('pantry-preference-disclaimer').length).toBe(1);
    expect(query('pantry-preference-disclaimer')?.textContent).toContain('::PreferenceWarning:Disclaimer');
    expect(queryAll('preference-warning-disclaimer').length).toBe(0);
  });

  it('no muestra el aviso si ninguna fila tiene una alerta visible', async () => {
    await create(() =>
      page([withWarning(MILK, PreferenceCheckStatus.NoMatch), withWarning(RICE, PreferenceCheckStatus.NoMatch)]),
    );

    expect(query('pantry-preference-summary')).toBeNull();
    expect(query('preference-warning')).toBeNull();
  });

  it('sin preferencias muestra el enlace una sola vez arriba y nada en las filas', async () => {
    await create(() =>
      page([withWarning(MILK, PreferenceCheckStatus.NoPreferences), withWarning(RICE, PreferenceCheckStatus.NoPreferences)]),
    );

    expect(queryAll('pantry-no-preferences').length).toBe(1);
    expect(query('pantry-preferences-link')?.getAttribute('href')).toBe('/preferences');
    expect(query('pantry-preference-disclaimer')).toBeNull();
    expect(query('preference-warning')).toBeNull();
  });

  it('no muestra nada de preferencias si el usuario apagó las alertas', async () => {
    await create(() =>
      page([
        withWarning(MILK, PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'], showAlerts: false }),
        withWarning(RICE, PreferenceCheckStatus.NoPreferences, { showAlerts: false }),
      ]),
    );

    expect(query('pantry-preference-summary')).toBeNull();
    expect(query('preference-warning')).toBeNull();
  });

  it('no muestra nada de preferencias si los ítems no traen advertencia', async () => {
    await create(() => page([MILK, RICE]));

    expect(query('pantry-preference-summary')).toBeNull();
    expect(query('preference-warning')).toBeNull();
  });
});

describe('expirationDateValidator', () => {
  const validate = (value: unknown) =>
    expirationDateValidator()({ value } as never);

  it('acepta vacío (dato no disponible) y fechas reales dentro del rango', () => {
    expect(validate('')).toBeNull();
    expect(validate(null)).toBeNull();
    expect(validate('2026-11-20')).toBeNull();
  });

  it('rechaza fechas inexistentes, mal formadas o fuera de rango', () => {
    expect(isValidIsoDate('2026-02-30')).toBe(false);
    expect(validate('2026-02-30')).toEqual({ invalidDate: true });
    expect(validate('20-11-2026')).toEqual({ invalidDate: true });
    expect(validate('1999-12-31')).toEqual({ invalidDate: true });
    expect(validate('2101-01-01')).toEqual({ invalidDate: true });
  });

  it('rechaza una fecha incompleta que el navegador entrega vacía', () => {
    expect(expirationDateValidator(() => true)({ value: '' } as never)).toEqual({ invalidDate: true });
  });
});
