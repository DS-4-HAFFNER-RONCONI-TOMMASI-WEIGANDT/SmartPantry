import { Component, Pipe, PipeTransform, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LocalizationPipe } from '@abp/ng.core';
import { PreferenceCheckStatus, PreferenceWarningDto } from '../../proxy/preferences';
import { PreferenceWarningComponent } from './preference-warning.component';

// ---------------------------------------------------------------------------
// Dobles de prueba: el pipe de localización de ABP se reemplaza por uno que
// devuelve la clave, para comprobar qué texto se usa.
// ---------------------------------------------------------------------------

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return params.length ? `${key}(${params.join(',')})` : key;
  }
}

/** Contenedor que le pasa la advertencia al componente, como lo hacen las pantallas. */
@Component({
  template: `<app-preference-warning [warning]="warning()" [compact]="compact()" />`,
  imports: [PreferenceWarningComponent],
})
class HostComponent {
  readonly warning = signal<PreferenceWarningDto | null | undefined>(null);
  readonly compact = signal(false);
}

function warningOf(status: PreferenceCheckStatus, changes: Partial<PreferenceWarningDto> = {}): PreferenceWarningDto {
  return { status, matchedAllergens: [], matchedIngredients: [], showAlerts: true, ...changes };
}

describe('PreferenceWarningComponent', () => {
  let fixture: ComponentFixture<HostComponent>;

  async function render(warning: PreferenceWarningDto | null | undefined, compact = false) {
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [provideRouter([])],
    });
    TestBed.overrideComponent(PreferenceWarningComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.warning.set(warning);
    fixture.componentInstance.compact.set(compact);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function query(test: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${test}"]`);
  }

  function queryAll(test: string): HTMLElement[] {
    return Array.from(fixture.nativeElement.querySelectorAll(`[data-test="${test}"]`));
  }

  it('muestra "Contiene" con los alérgenos localizados y los términos vigilados (Match)', async () => {
    await render(
      warningOf(PreferenceCheckStatus.Match, {
        matchedAllergens: ['en:milk', 'en:gluten'],
        matchedIngredients: ['aceite de palma'],
      }),
    );

    const match = query('preference-warning-match');
    expect(match?.textContent?.replace(/\s+/g, ' ')).toContain('::PreferenceWarning:Contains ::Allergen:milk');
    const items = queryAll('preference-warning-item').map(i => i.textContent?.trim());
    expect(items).toEqual(['::Allergen:milk', '::Allergen:gluten', 'aceite de palma']);
    expect(match?.textContent?.replace(/\s+/g, ' ')).toContain('::Allergen:milk, ::Allergen:gluten, aceite de palma');
    expect(query('preference-warning')?.classList).toContain('alert-warning');
  });

  it('muestra un alérgeno desconocido como texto legible (Match)', async () => {
    await render(warningOf(PreferenceCheckStatus.Match, { matchedAllergens: ['en:kiwi-fruit'] }));

    expect(queryAll('preference-warning-item').map(i => i.textContent?.trim())).toEqual(['kiwi fruit']);
  });

  it('avisa que no se puede verificar cuando faltan datos (NotVerifiable)', async () => {
    await render(warningOf(PreferenceCheckStatus.NotVerifiable));

    expect(query('preference-warning-not-verifiable')?.textContent).toContain('::PreferenceWarning:NotVerifiable');
    expect(query('preference-warning-no-match')).toBeNull();
    expect(query('preference-warning-match')).toBeNull();
  });

  it('dice "sin coincidencias en los datos disponibles" (NoMatch)', async () => {
    await render(warningOf(PreferenceCheckStatus.NoMatch));

    expect(query('preference-warning-no-match')?.textContent).toContain('::PreferenceWarning:NoMatch');
    expect(query('preference-warning-not-verifiable')).toBeNull();
  });

  it('enlaza a Mis preferencias cuando el usuario no tiene (NoPreferences, que vale 0)', async () => {
    await render(warningOf(PreferenceCheckStatus.NoPreferences));

    expect(query('preference-warning-no-preferences')?.textContent).toContain('::PreferenceWarning:NoPreferences');
    expect(query('preference-warning-link')?.getAttribute('href')).toBe('/preferences');
  });

  it.each([
    PreferenceCheckStatus.Match,
    PreferenceCheckStatus.NotVerifiable,
    PreferenceCheckStatus.NoMatch,
    PreferenceCheckStatus.NoPreferences,
  ])('siempre muestra el aviso de que no es un diagnóstico (estado %s)', async status => {
    await render(warningOf(status, { matchedAllergens: ['en:milk'] }));

    expect(query('preference-warning-disclaimer')?.textContent).toContain('::PreferenceWarning:Disclaimer');
  });

  it('no muestra nada si el usuario apagó las alertas (ShowAlerts = false)', async () => {
    await render(warningOf(PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'], showAlerts: false }));

    expect(query('preference-warning')).toBeNull();
  });

  it.each([null, undefined])('no muestra nada si no hay advertencia (%s)', async warning => {
    await render(warning);

    expect(query('preference-warning')).toBeNull();
  });

  it('no muestra nada si la advertencia no trae estado', async () => {
    await render({ showAlerts: true });

    expect(query('preference-warning')).toBeNull();
  });

  // -------------------------------------------------------------------------
  // Modo compacto (listas como Mi despensa)
  // -------------------------------------------------------------------------

  it('compacto: muestra "Contiene" en una línea, sin recuadro y sin el aviso (Match)', async () => {
    await render(
      warningOf(PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'], matchedIngredients: ['aceite de palma'] }),
      true,
    );

    const container = query('preference-warning')!;
    expect(container.classList).not.toContain('alert');
    expect(container.classList).toContain('text-warning-emphasis');
    expect(query('preference-warning-match')?.textContent?.replace(/\s+/g, ' ')).toContain(
      '::PreferenceWarning:Contains ::Allergen:milk, aceite de palma',
    );
    expect(query('preference-warning-disclaimer')).toBeNull();
  });

  it('compacto: muestra "No se puede verificar", sin recuadro y sin el aviso (NotVerifiable)', async () => {
    await render(warningOf(PreferenceCheckStatus.NotVerifiable), true);

    expect(query('preference-warning')!.classList).not.toContain('alert');
    expect(query('preference-warning-not-verifiable')?.textContent).toContain('::PreferenceWarning:NotVerifiable');
    expect(query('preference-warning-disclaimer')).toBeNull();
  });

  it.each([PreferenceCheckStatus.NoMatch, PreferenceCheckStatus.NoPreferences])(
    'compacto: no muestra nada en el estado %s (no es una alerta)',
    async status => {
      await render(warningOf(status), true);

      expect(query('preference-warning')).toBeNull();
    },
  );

  it('compacto: no muestra nada si el usuario apagó las alertas', async () => {
    await render(warningOf(PreferenceCheckStatus.Match, { matchedAllergens: ['en:milk'], showAlerts: false }), true);

    expect(query('preference-warning')).toBeNull();
  });

  it('sin compacto muestra NoMatch completo, con recuadro y aviso (como en el detalle)', async () => {
    await render(warningOf(PreferenceCheckStatus.NoMatch), false);

    expect(query('preference-warning')!.classList).toContain('alert');
    expect(query('preference-warning-no-match')).not.toBeNull();
    expect(query('preference-warning-disclaimer')).not.toBeNull();
  });

  it('se actualiza cuando cambia la advertencia', async () => {
    await render(warningOf(PreferenceCheckStatus.NoMatch));

    fixture.componentInstance.warning.set(warningOf(PreferenceCheckStatus.NotVerifiable));
    fixture.detectChanges();

    expect(query('preference-warning-no-match')).toBeNull();
    expect(query('preference-warning-not-verifiable')).not.toBeNull();
  });
});
