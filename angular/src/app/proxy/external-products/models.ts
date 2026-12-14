import type { ExternalProductLookupStatus } from './external-product-lookup-status.enum';
import type { PreferenceWarningDto } from '../preferences/models';
import type { PagedResultRequestDto } from '@abp/ng.core';

export interface ExternalProductLookupResultDto {
  status?: ExternalProductLookupStatus;
  barcode?: string;
  name?: string | null;
  brand?: string | null;
  imageUrl?: string | null;
  categories?: string[] | null;
  ingredientsText?: string | null;
  allergenTags?: string[] | null;
  nutriScore?: string | null;
  novaGroup?: number | null;
  missingFields?: string[];
  preferenceWarning?: PreferenceWarningDto | null;
}

export interface ExternalProductSearchDto {
  barcode: string;
}

export interface ExternalProductSearchResultDto {
  status?: ExternalProductLookupStatus;
  totalCount?: number;
  items?: ExternalProductSummaryDto[];
}

export interface ExternalProductSummaryDto {
  barcode?: string;
  name?: string | null;
  brand?: string | null;
  imageUrl?: string | null;
  nutriScore?: string | null;
}

export interface ExternalProductTextSearchDto extends PagedResultRequestDto {
  text: string;
  maxResultCount: number;
}
