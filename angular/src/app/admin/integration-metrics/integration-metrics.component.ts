import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LocalizationPipe } from '@abp/ng.core';
import {
  IntegrationMetricsService,
  IntegrationMetricsSummaryDto,
} from '../../proxy/integration-metrics';

/** Estados de la pantalla: carga, error, sin llamadas en el rango y resultados. */
export type IntegrationMetricsState = 'loading' | 'error' | 'empty' | 'loaded';

/** Rangos que se pueden elegir. 90 es el máximo del servidor (IntegrationMetricsConsts). */
export const RANGE_OPTIONS_DAYS: readonly number[] = [7, 30, 90];

const MS_PER_DAY = 24 * 60 * 60 * 1000;

/**
 * HU-05 - Métricas de la integración con Open Food Facts, para el administrador.
 *
 * Solo lectura. El menú y la ruta piden el permiso TP04.IntegrationMetrics, pero la
 * seguridad real es del servidor: sin el permiso, la API responde 403.
 */
@Component({
  selector: 'app-integration-metrics',
  templateUrl: './integration-metrics.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, LocalizationPipe],
})
export class IntegrationMetricsComponent {
  private readonly metricsService = inject(IntegrationMetricsService);
  private readonly destroyRef = inject(DestroyRef);

  readonly rangeOptions = RANGE_OPTIONS_DAYS;

  readonly state = signal<IntegrationMetricsState>('loading');
  readonly rangeDays = signal(RANGE_OPTIONS_DAYS[0]);
  readonly summary = signal<IntegrationMetricsSummaryDto>({});

  constructor() {
    this.load();
  }

  changeRange(days: string): void {
    this.rangeDays.set(Number(days));
    this.load();
  }

  load(): void {
    this.state.set('loading');

    // Se mandan los dos extremos, calculados con el mismo instante. Si se mandara solo
    // "desde", el servidor completaría "hasta" unos milisegundos después y el rango de
    // 90 días superaría el máximo permitido (400).
    const to = new Date();
    const from = new Date(to.getTime() - this.rangeDays() * MS_PER_DAY);

    // skipHandleError: el error lo muestra esta pantalla (con "Reintentar"). Sin esto,
    // ABP además abriría su propio diálogo de error.
    this.metricsService
      .getSummary(
        { from: from.toISOString(), to: to.toISOString() },
        { skipHandleError: true },
      )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: summary => {
          this.summary.set(summary);
          this.state.set(summary.totalCalls ? 'loaded' : 'empty');
        },
        error: () => this.state.set('error'),
      });
  }
}
