import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LocalizationPipe } from '@abp/ng.core';
import { NEVER, Observable, of, throwError } from 'rxjs';
import { ExternalCallOperation } from '../../proxy/external-products';
import {
  IntegrationMetricsService,
  IntegrationMetricsSummaryDto,
} from '../../proxy/integration-metrics';
import { IntegrationMetricsComponent } from './integration-metrics.component';

// Dobles de prueba: sin red ni servidor. El proxy generado se reemplaza por un mock y
// el pipe de localización devuelve la clave, para comprobar qué texto se usa.

@Pipe({ name: 'abpLocalization' })
class FakeLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return params.length ? `${key}(${params.join(',')})` : key;
  }
}

const MS_PER_DAY = 24 * 60 * 60 * 1000;

const SUMMARY: IntegrationMetricsSummaryDto = {
  totalCalls: 10,
  operations: [
    {
      operation: ExternalCallOperation.BarcodeLookup,
      totalCalls: 10,
      successCount: 4,
      notFoundCount: 3,
      rateLimitedCount: 2,
      unavailableCount: 1,
      averageDurationMs: 250.4,
    },
    {
      operation: ExternalCallOperation.TextSearch,
      totalCalls: 0,
      successCount: 0,
      notFoundCount: 0,
      rateLimitedCount: 0,
      unavailableCount: 0,
      averageDurationMs: null,
    },
  ],
};

describe('IntegrationMetricsComponent', () => {
  let fixture: ComponentFixture<IntegrationMetricsComponent>;
  let service: { getSummary: ReturnType<typeof vi.fn> };

  function create(
    getSummary: () => Observable<IntegrationMetricsSummaryDto> = () => of(SUMMARY),
  ): void {
    service = { getSummary: vi.fn(getSummary) };

    TestBed.configureTestingModule({
      imports: [IntegrationMetricsComponent],
      providers: [{ provide: IntegrationMetricsService, useValue: service }],
    });
    TestBed.overrideComponent(IntegrationMetricsComponent, {
      remove: { imports: [LocalizationPipe] },
      add: { imports: [FakeLocalizationPipe] },
    });

    fixture = TestBed.createComponent(IntegrationMetricsComponent);
    fixture.detectChanges();
  }

  function query(selector: string): HTMLElement | null {
    return fixture.nativeElement.querySelector(`[data-test="${selector}"]`);
  }

  function texts(selector: string): string[] {
    const elements: HTMLElement[] = Array.from(
      fixture.nativeElement.querySelectorAll(`[data-test="${selector}"]`),
    );
    return elements.map(e => e.textContent?.trim() ?? '');
  }

  function rangeSelect(): HTMLSelectElement {
    return query('metrics-range') as HTMLSelectElement;
  }

  /** Días entre "desde" y "hasta" de la última petición. */
  function requestedDays(): number {
    const input = service.getSummary.mock.lastCall![0];
    return (Date.parse(input.to) - Date.parse(input.from)) / MS_PER_DAY;
  }

  it('al abrir pide los últimos 7 días y maneja el error en la propia pantalla', () => {
    create();

    expect(service.getSummary).toHaveBeenCalledTimes(1);
    expect(requestedDays()).toBe(7);
    expect(service.getSummary.mock.lastCall![1]).toEqual({ skipHandleError: true });
    expect(rangeSelect().value).toBe('7');
  });

  it('ofrece 7, 30 y 90 días, y al cambiar el rango vuelve a consultar', () => {
    create();
    expect(Array.from(rangeSelect().options).map(o => o.value)).toEqual(['7', '30', '90']);

    rangeSelect().value = '90';
    rangeSelect().dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(service.getSummary).toHaveBeenCalledTimes(2);
    // Exactamente 90: un milisegundo más y el servidor lo rechazaría.
    expect(requestedDays()).toBe(90);
    expect(rangeSelect().value).toBe('90');
  });

  it('mientras carga muestra el indicador y deshabilita el selector', () => {
    create(() => NEVER);

    expect(query('metrics-loading')).not.toBeNull();
    expect(rangeSelect().disabled).toBe(true);
  });

  it('si falla muestra el error y Reintentar vuelve a consultar', () => {
    let fail = true;
    create(() => (fail ? throwError(() => new Error('500')) : of(SUMMARY)));
    expect(query('metrics-error')).not.toBeNull();

    fail = false;
    query('metrics-retry')!.click();
    fixture.detectChanges();

    expect(query('metrics-error')).toBeNull();
    expect(texts('metrics-operation').length).toBe(2);
  });

  it('sin llamadas en el rango muestra el estado vacío', () => {
    create(() => of({ ...SUMMARY, totalCalls: 0 }));

    expect(query('metrics-empty')).not.toBeNull();
    expect(query('metrics-operation')).toBeNull();
  });

  it('muestra cada operación con su nombre localizado, no con el número', () => {
    create();

    expect(texts('metrics-operation-name')).toEqual([
      '::Enum:ExternalCallOperation.1',
      '::Enum:ExternalCallOperation.2',
    ]);
  });

  it('muestra los totales por resultado de cada operación', () => {
    create();

    expect(query('metrics-total')!.textContent).toContain('10');
    expect(texts('metrics-calls')).toEqual(['10', '0']);
    expect(texts('metrics-success')).toEqual(['4', '0']);
    expect(texts('metrics-not-found')).toEqual(['3', '0']);
    expect(texts('metrics-rate-limited')).toEqual(['2', '0']);
    expect(texts('metrics-unavailable')).toEqual(['1', '0']);
  });

  it('duración promedio: redondeada, y "No disponible" si no hubo llamadas', () => {
    create();

    expect(texts('metrics-duration')).toEqual(['250 ms', '::IntegrationMetrics:NotAvailable']);
  });

  it('una duración promedio de 0 se muestra como 0, no como faltante', () => {
    create(() =>
      of({ totalCalls: 1, operations: [{ ...SUMMARY.operations![0], averageDurationMs: 0 }] }),
    );

    expect(texts('metrics-duration')).toEqual(['0 ms']);
  });
});
