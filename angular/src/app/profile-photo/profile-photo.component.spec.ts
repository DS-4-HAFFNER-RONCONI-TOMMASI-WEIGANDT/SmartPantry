import { Component, Pipe, PipeTransform, input } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { ButtonComponent, ToasterService } from '@abp/ng.theme.shared';
import { NEVER, Observable, of, throwError } from 'rxjs';
import { ProfilePhotoDto, UpdateProfilePhotoDto, UserPreferenceService } from '../proxy/preferences';
import { ProfilePhotoComponent } from './profile-photo.component';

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
  getMyPhoto: ReturnType<typeof vi.fn>;
  updateMyPhoto: ReturnType<typeof vi.fn>;
};

const PHOTO = 'https://ejemplo.com/foto.png';
const NEW_PHOTO = 'https://ejemplo.com/nueva.png';

describe('ProfilePhotoComponent', () => {
  let fixture: ComponentFixture<ProfilePhotoComponent>;
  let component: ProfilePhotoComponent;
  let service: UserPreferenceServiceMock;
  let toaster: { success: ReturnType<typeof vi.fn> };

  async function create(getMyPhoto: () => Observable<ProfilePhotoDto>) {
    service = {
      getMyPhoto: vi.fn(getMyPhoto),
      updateMyPhoto: vi.fn((input: UpdateProfilePhotoDto) => of({ photoUrl: input.photoUrl ?? null })),
    };
    toaster = { success: vi.fn() };

    TestBed.configureTestingModule({
      imports: [ProfilePhotoComponent],
      providers: [
        provideRouter([]),
        { provide: UserPreferenceService, useValue: service },
        { provide: ToasterService, useValue: toaster },
      ],
    });
    TestBed.overrideComponent(ProfilePhotoComponent, {
      remove: { imports: [LocalizationPipe, ButtonComponent] },
      add: { imports: [FakeLocalizationPipe, FakeButtonComponent] },
    });

    fixture = TestBed.createComponent(ProfilePhotoComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function typeUrl(value: string): void {
    const field = query('photo-url') as HTMLInputElement;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function submit(): void {
    (query('photo-form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  function saveButton(): HTMLButtonElement {
    return query('save') as HTMLButtonElement;
  }

  // -------------------------------------------------------------------------
  // Cuatro estados
  // -------------------------------------------------------------------------

  it('muestra el estado de carga mientras la respuesta está pendiente', async () => {
    await create(() => NEVER);

    expect(component.state()).toBe('loading');
    expect(query('photo-loading')).not.toBeNull();
    expect(query('photo-form')).toBeNull();
  });

  it('muestra el estado de error con Reintentar si falla la carga', async () => {
    await create(() => throwError(() => ({ status: 0 })));

    expect(component.state()).toBe('error');
    expect(query('photo-error')?.textContent).toContain('::ProfilePhoto:LoadError');
    expect(query('photo-form')).toBeNull();
  });

  it('pide la foto sin el diálogo de error de ABP porque la pantalla muestra el suyo', async () => {
    await create(() => of({ photoUrl: null }));

    expect(service.getMyPhoto).toHaveBeenCalledWith({ skipHandleError: true });
  });

  it('al reintentar vuelve a pedir la foto y muestra el formulario', async () => {
    await create(() => throwError(() => ({ status: 0 })));
    service.getMyPhoto.mockImplementation(() => of({ photoUrl: PHOTO }));

    query('photo-retry')!.click();
    fixture.detectChanges();

    expect(service.getMyPhoto).toHaveBeenCalledTimes(2);
    expect(component.state()).toBe('loaded');
    expect(query('photo-form')).not.toBeNull();
  });

  it('muestra el estado vacío con el ícono genérico si no tiene foto', async () => {
    await create(() => of({ photoUrl: null }));

    expect(component.state()).toBe('empty');
    expect(query('photo-empty')).not.toBeNull();
    expect(query('photo-placeholder')).not.toBeNull();
    expect(query('photo-preview')).toBeNull();
    expect(query('remove')).toBeNull(); // no hay foto que quitar
    expect((query('photo-url') as HTMLInputElement).value).toBe('');
  });

  it('muestra la foto guardada en la vista previa y en el campo', async () => {
    await create(() => of({ photoUrl: PHOTO }));

    expect(component.state()).toBe('loaded');
    expect((query('photo-preview') as HTMLImageElement).src).toBe(PHOTO);
    expect((query('photo-url') as HTMLInputElement).value).toBe(PHOTO);
    expect(query('remove')).not.toBeNull();
  });

  it('enlaza a la pantalla de cuenta de ABP para nombre y correo', async () => {
    await create(() => of({ photoUrl: null }));

    expect(query('account-link')?.getAttribute('href')).toBe('/account/manage');
  });

  // -------------------------------------------------------------------------
  // Vista previa
  // -------------------------------------------------------------------------

  it('muestra en la vista previa la dirección escrita si es válida', async () => {
    await create(() => of({ photoUrl: PHOTO }));

    typeUrl(NEW_PHOTO);

    expect((query('photo-preview') as HTMLImageElement).src).toBe(NEW_PHOTO);
  });

  it('muestra el ícono genérico si la imagen no carga', async () => {
    await create(() => of({ photoUrl: PHOTO }));

    query('photo-preview')!.dispatchEvent(new Event('error'));
    fixture.detectChanges();

    expect(query('photo-preview')).toBeNull();
    expect(query('photo-placeholder')).not.toBeNull();
    expect(query('photo-broken')).not.toBeNull();
  });

  it('vuelve a intentar la vista previa al escribir otra dirección', async () => {
    await create(() => of({ photoUrl: PHOTO }));
    query('photo-preview')!.dispatchEvent(new Event('error'));
    fixture.detectChanges();

    typeUrl(NEW_PHOTO);

    expect((query('photo-preview') as HTMLImageElement).src).toBe(NEW_PHOTO);
  });

  // -------------------------------------------------------------------------
  // Validación
  // -------------------------------------------------------------------------

  it.each(['foto.png', 'ftp://ejemplo.com/a.png', 'javascript:alert(1)', 'https://ejemplo .com/a.png'])(
    'rechaza "%s" y deshabilita Guardar',
    async url => {
      await create(() => of({ photoUrl: null }));

      typeUrl(url);

      expect(query('error-url')).not.toBeNull();
      expect(saveButton().disabled).toBe(true);
    },
  );

  it('acepta 500 caracteres y rechaza 501', async () => {
    await create(() => of({ photoUrl: null }));
    const prefix = 'https://ejemplo.com/';

    typeUrl(prefix + 'a'.repeat(500 - prefix.length));
    expect(query('error-maxlength')).toBeNull();
    expect(saveButton().disabled).toBe(false);

    typeUrl(prefix + 'a'.repeat(501 - prefix.length));
    expect(query('error-maxlength')?.textContent).toContain('::ProfilePhoto:Validation:MaxLength(500)');
    expect(saveButton().disabled).toBe(true);
  });

  it('no envía una dirección inválida', async () => {
    await create(() => of({ photoUrl: null }));
    typeUrl('foto.png');

    submit();

    expect(service.updateMyPhoto).not.toHaveBeenCalled();
  });

  // -------------------------------------------------------------------------
  // Guardar, quitar y descartar
  // -------------------------------------------------------------------------

  it('guarda la dirección recortada y muestra el mensaje de éxito', async () => {
    await create(() => of({ photoUrl: null }));
    typeUrl(`  ${NEW_PHOTO}  `);

    submit();

    expect(service.updateMyPhoto).toHaveBeenCalledWith({ photoUrl: NEW_PHOTO });
    expect(toaster.success).toHaveBeenCalledWith('::ProfilePhoto:SavedSuccessfully');
    expect(component.state()).toBe('loaded');
    expect(component.savedUrl()).toBe(NEW_PHOTO);
  });

  it('guardar con el campo vacío quita la foto', async () => {
    await create(() => of({ photoUrl: PHOTO }));
    typeUrl('');

    submit();

    expect(service.updateMyPhoto).toHaveBeenCalledWith({ photoUrl: null });
    expect(toaster.success).toHaveBeenCalledWith('::ProfilePhoto:RemovedSuccessfully');
    expect(component.state()).toBe('empty');
  });

  it('Quitar foto envía null y vuelve al estado vacío', async () => {
    await create(() => of({ photoUrl: PHOTO }));

    query('remove')!.click();
    fixture.detectChanges();

    expect(service.updateMyPhoto).toHaveBeenCalledWith({ photoUrl: null });
    expect(toaster.success).toHaveBeenCalledWith('::ProfilePhoto:RemovedSuccessfully');
    expect(component.state()).toBe('empty');
    expect(query('photo-placeholder')).not.toBeNull();
  });

  it('deshabilita Guardar y Quitar mientras guarda', async () => {
    await create(() => of({ photoUrl: PHOTO }));
    service.updateMyPhoto.mockImplementation(() => NEVER);
    typeUrl(NEW_PHOTO);

    submit();

    expect(saveButton().disabled).toBe(true);
    expect((query('remove') as HTMLButtonElement).disabled).toBe(true);
    submit(); // un segundo envío no vuelve a llamar al servidor
    expect(service.updateMyPhoto).toHaveBeenCalledTimes(1);
  });

  it('conserva lo ingresado si el servidor rechaza la dirección', async () => {
    await create(() => of({ photoUrl: PHOTO }));
    service.updateMyPhoto.mockImplementation(() => throwError(() => ({ status: 403 })));
    typeUrl(NEW_PHOTO);

    submit();

    expect((query('photo-url') as HTMLInputElement).value).toBe(NEW_PHOTO);
    expect(component.savedUrl()).toBe(PHOTO);
    expect(component.saving()).toBe(false);
    expect(toaster.success).not.toHaveBeenCalled();
  });

  it('descartar cambios vuelve a la foto guardada sin llamar al servidor', async () => {
    await create(() => of({ photoUrl: PHOTO }));
    typeUrl(NEW_PHOTO);

    query('discard')!.click();
    fixture.detectChanges();

    expect((query('photo-url') as HTMLInputElement).value).toBe(PHOTO);
    expect((query('discard') as HTMLButtonElement).disabled).toBe(true);
    expect(service.updateMyPhoto).not.toHaveBeenCalled();
  });
});
