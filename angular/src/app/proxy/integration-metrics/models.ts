import type { ExternalCallOperation } from '../external-products/external-call-operation.enum';

export interface GetIntegrationMetricsInput {
  from?: string | null;
  to?: string | null;
}

export interface IntegrationMetricsSummaryDto {
  from?: string;
  to?: string;
  totalCalls?: number;
  operations?: IntegrationOperationMetricsDto[];
}

export interface IntegrationOperationMetricsDto {
  operation?: ExternalCallOperation;
  totalCalls?: number;
  successCount?: number;
  notFoundCount?: number;
  rateLimitedCount?: number;
  unavailableCount?: number;
  averageDurationMs?: number | null;
}
