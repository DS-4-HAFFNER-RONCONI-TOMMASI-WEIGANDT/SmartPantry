import type { GetIntegrationMetricsInput, IntegrationMetricsSummaryDto } from './models';
import { RestService, Rest } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class IntegrationMetricsService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  getSummary = (input: GetIntegrationMetricsInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, IntegrationMetricsSummaryDto>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/integration-metrics/summary',
      params: { from: input.from, to: input.to },
    },
    { apiName: this.apiName,...config });
}