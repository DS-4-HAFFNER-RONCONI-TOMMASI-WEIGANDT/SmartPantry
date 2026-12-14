import { Component, Pipe, PipeTransform, input } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LocalizationPipe } from '@abp/ng.core';
import { ButtonComponent, ToasterService } from '@abp/ng.theme.shared';
import { NEVER, Observable, of, throwError } from 'rxjs';
import { UserPreferenceDto, UserPreferenceService } from '../proxy/preferences';
import { PreferencesComponent } from './preferences.component';
import { allergenLocalizationKey, normalizeTerm } from './preference.rules';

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

type UserPreferenceServiceMock = {
  getAvailableAllergens: ReturnType<typeof vi.fn>;
  getMine: ReturnType<typeof vi.fn>;
  updateMine: ReturnType<typeof vi.fn>;
};

const CATALOG = ['en:gluten', 'en:eggs', 'en:milk'];

const DEFAULTS: UserPreferenceDto = { watchedAllergens: [], watchedIngredients: [], showAlerts: true };

const SAVED: UserPreferenceDto = {
  watchedAllergens: ['en:milk'],
  watchedIngredients: ['aceite de palma'],
  showAlerts: false,
};

describe('PreferencesComponent', () => {
  let fixture: ComponentFixture<PreferencesComponent>;
  let component: PreferencesComponent;
  let service: UserPreferenceServiceMock;
  let toaster: { success: ReturnType<typeof vi.fn> };

  async function create(
    getMine: () => Observable<UserPreferenceDto>,
    getAvailableAllergens: () => Observable<string[]> = () => of(CATALOG),
  ) {
    service = {
      getAvailableAllergens: vi.fn(getAvailableAllergens),
      getMine: vi.fn(getMine),
      updateMine: vi.fn(input => of(input as UserPreferenceDto)),
    };
    toaster = { success: vi.fn() };

    TestBed.configureTestingModule({
      imports: [PreferencesComponent],
      providers: [
        { provide: UserPreferenceService, useValue: service },
        { provide: ToasterService, useValue: toaster },
      ],
    });
    TestBed.overrideComponent(PreferencesComponent, {
      remove: { imports: [LocalizationPipe, ButtonComponent] },
      add: { imports: [FakeLocalizationPipe, FakeButtonComponent] },
    });

    fixture = TestBed.createComponent(PreferencesComponent);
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

  function typeIngredient(value: string): void {
    const field = fixture.nativeElement.querySelector('#new-ingredient') as HTMLInputElement;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function addIngredient(value: string): void {
    typeIngredient(value);
    query('add-ingredient')!.click();
    fixture.detectChanges();
  }

  function submit(): void {
    const form = query('preferences-form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  // -------------------------------------------------------------------------
  // Cuatro estados
  // -------------------------------------------------------------------------

  it('muestra el estado de carga mientras la respuesta está pendiente', async () => {
    await create(() => NEVER);

    expect(component.state()).toBe('loading');
    expect(query('preferences-loading')).not.toBeNull();
    expect(query('preferences-form')).toBeNull();
    expect(query('preferences-error')).toBeNull();
  });

  it('muestra el estado de error si falla la carga de las preferencias', async () => {
    await create(() => throwError(() => ({ status: 0 })));

    expect(component.state()).toBe('error');
    expect(query('preferences-error')?.textContent).toContain('::Preferences:LoadError');
    expect(query('preferences-retry')).not.toBeNull();
    expect(query('preferences-form')).toBeNull();
  });

  it('muestra el estado de error si falla la carga del catálogo y no pide las preferencias', async () => {
    await create(() => of(SAVED), () => throwError(() => ({ status: 500 })));

    expect(component.state()).toBe('error');
    expect(service.getMine).not.toHaveBeenCalled();
  });

  it('pide los datos sin el diálogo de error de ABP porque la pantalla muestra el suyo', async () => {
    await create(() => of(SAVED));

    expect(service.getAvailableAllergens).toHaveBeenCalledWith({ skipHandleError: true });
    expect(service.getMine).toHaveBeenCalledWith({ skipHandleError: true });
  });

  it('al reintentar vuelve a pedir los datos y muestra el formulario', async () => {
    await create(() => throwError(() => ({ status: 0 })));
    service.getMine.mockImplementation(() => of(SAVED));

    query('preferences-retry')!.click();
    fixture.detectChanges();

    expect(service.getMine).toHaveBeenCalledTimes(2);
    expect(component.state()).toBe('loaded');
    expect(query('preferences-form')).not.toBeNull();
  });

  it('muestra el estado vacío con el formulario y los valores por defecto si no hay preferencias', async () => {
    await create(() => of(DEFAULTS));

    expect(component.state()).toBe('empty');
    expect(query('preferences-empty')?.textContent).toContain('::Preferences:Empty');
    expect(query('preferences-form')).not.toBeNull();
    expect(query('no-ingredients')).not.toBeNull();
    expect((query('show-alerts') as HTMLInputElement).checked).toBe(true);
  });

  it('muestra las preferencias guardadas', async () => {
    await create(() => of(SAVED));

    expect(component.state()).toBe('loaded');
    expect(query('preferences-empty')).toBeNull();

    const checked = queryAll('allergen-checkbox').map(c => (c as HTMLInputElement).checked);
    expect(checked).toEqual([false, false, true]); // gluten, eggs, milk

    expect(queryAll('ingredient-name').map(i => i.textContent?.trim())).toEqual(['aceite de palma']);
    expect((query('show-alerts') as HTMLInputElement).checked).toBe(false);
  });

  it('muestra los alérgenos con su clave de localización', async () => {
    await create(() => of(DEFAULTS));

    expect(fixture.nativeElement.textContent).toContain('::Allergen:milk');
    expect(fixture.nativeElement.textContent).toContain('::Allergen:gluten');
  });

  it('muestra siempre el aviso de que la alerta no es un diagnóstico', async () => {
    await create(() => NEVER);
    expect(query('preferences-disclaimer')?.textContent).toContain('::Preferences:Disclaimer');
  });

  // -------------------------------------------------------------------------
  // Edición de la lista
  // -------------------------------------------------------------------------

  it('marca y desmarca alérgenos', async () => {
    await create(() => of(DEFAULTS));

    component.toggleAllergen('en:gluten', true);
    component.toggleAllergen('en:milk', true);
    component.toggleAllergen('en:gluten', false);

    expect(component.form.controls.watchedAllergens.value).toEqual(['en:milk']);
    expect(component.form.dirty).toBe(true);
  });

  it('agrega un ingrediente recortado y limpia el campo', async () => {
    await create(() => of(DEFAULTS));

    addIngredient('  aceite de palma  ');

    expect(component.form.controls.watchedIngredients.value).toEqual(['aceite de palma']);
    expect(component.newIngredient.value).toBe('');
    expect(queryAll('ingredient')).toHaveLength(1);
  });

  it('no agrega un ingrediente vacío', async () => {
    await create(() => of(DEFAULTS));

    addIngredient('   ');

    expect(component.form.controls.watchedIngredients.value).toEqual([]);
  });

  it('quita un ingrediente de la lista', async () => {
    await create(() => of(SAVED));

    query('remove-ingredient')!.click();
    fixture.detectChanges();

    expect(component.form.controls.watchedIngredients.value).toEqual([]);
    expect(query('no-ingredients')).not.toBeNull();
  });

  // -------------------------------------------------------------------------
  // Validación (mismas reglas que el servidor)
  // -------------------------------------------------------------------------

  it('rechaza un ingrediente repetido sin distinguir mayúsculas ni acentos', async () => {
    await create(() => of(DEFAULTS));

    addIngredient('Maní');
    addIngredient('MANI');

    expect(component.form.controls.watchedIngredients.value).toEqual(['Maní']);
    expect(query('error-ingredient-duplicate')).not.toBeNull();
  });

  it('rechaza un ingrediente con coma', async () => {
    await create(() => of(DEFAULTS));

    addIngredient('leche, soja');

    expect(component.form.controls.watchedIngredients.value).toEqual([]);
    expect(query('error-ingredient-comma')).not.toBeNull();
  });

  it('acepta 50 caracteres y rechaza 51', async () => {
    await create(() => of(DEFAULTS));

    addIngredient('a'.repeat(51));
    expect(query('error-ingredient-maxlength')).not.toBeNull();
    expect(component.form.controls.watchedIngredients.value).toEqual([]);

    addIngredient('a'.repeat(50));
    expect(component.form.controls.watchedIngredients.value).toEqual(['a'.repeat(50)]);
  });

  it('no permite más de 20 ingredientes', async () => {
    await create(() => of(DEFAULTS));

    for (let i = 1; i <= 20; i++) {
      addIngredient(`ingrediente ${i}`);
    }
    addIngredient('uno más');

    expect(component.form.controls.watchedIngredients.value).toHaveLength(20);
    expect(query('error-ingredient-max')?.textContent).toContain('::Preferences:Validation:MaxIngredients(20)');
  });

  // -------------------------------------------------------------------------
  // Guardar y cancelar
  // -------------------------------------------------------------------------

  it('guarda las preferencias elegidas y muestra el mensaje de éxito', async () => {
    await create(() => of(DEFAULTS));

    component.toggleAllergen('en:milk', true);
    addIngredient('soja');
    component.form.controls.showAlerts.setValue(false);
    submit();

    expect(service.updateMine).toHaveBeenCalledWith({
      watchedAllergens: ['en:milk'],
      watchedIngredients: ['soja'],
      showAlerts: false,
    });
    expect(toaster.success).toHaveBeenCalledWith('::Preferences:SavedSuccessfully');
    expect(component.state()).toBe('loaded');
    expect(component.form.pristine).toBe(true);
  });

  it('deshabilita Guardar mientras guarda', async () => {
    await create(() => of(DEFAULTS));
    service.updateMine.mockImplementation(() => NEVER);

    submit();

    expect(component.saving()).toBe(true);
    expect((query('save') as HTMLButtonElement).disabled).toBe(true);

    submit(); // un segundo envío no vuelve a llamar al servidor
    expect(service.updateMine).toHaveBeenCalledTimes(1);
  });

  it('conserva lo ingresado si el servidor rechaza los datos', async () => {
    await create(() => of(DEFAULTS));
    service.updateMine.mockImplementation(() => throwError(() => ({ status: 403 })));

    component.toggleAllergen('en:eggs', true);
    addIngredient('soja');
    submit();

    expect(component.saving()).toBe(false);
    expect(toaster.success).not.toHaveBeenCalled();
    expect(component.form.controls.watchedAllergens.value).toEqual(['en:eggs']);
    expect(component.form.controls.watchedIngredients.value).toEqual(['soja']);
  });

  it('descartar cambios vuelve a lo guardado sin llamar al servidor', async () => {
    await create(() => of(SAVED));
    expect((query('discard') as HTMLButtonElement).disabled).toBe(true);

    component.toggleAllergen('en:gluten', true);
    addIngredient('soja');
    expect((query('discard') as HTMLButtonElement).disabled).toBe(false);

    query('discard')!.click();
    fixture.detectChanges();

    expect(component.form.controls.watchedAllergens.value).toEqual(['en:milk']);
    expect(component.form.controls.watchedIngredients.value).toEqual(['aceite de palma']);
    expect(service.updateMine).not.toHaveBeenCalled();
  });
});

describe('preference.rules', () => {
  it('normaliza mayúsculas y acentos y conserva la ñ', () => {
    expect(normalizeTerm('  Maní  ')).toBe('mani');
    expect(normalizeTerm('Crème Fraîche')).toBe('creme fraiche');
    expect(normalizeTerm('àâä èêë ìîï òôö ùûü ç')).toBe('aaa eee iii ooo uuu c');
    expect(normalizeTerm('Ñandú')).toBe('ñandu');
  });

  it('arma la clave de localización del alérgeno', () => {
    expect(allergenLocalizationKey('en:milk')).toBe('::Allergen:milk');
  });
});
