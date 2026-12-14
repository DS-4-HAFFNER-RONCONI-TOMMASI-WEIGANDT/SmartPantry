import type { AuditedEntityDto } from '@abp/ng.core';
import type { ExternalProductLookupStatus } from '../external-products/external-product-lookup-status.enum';
import type { PreferenceWarningDto } from '../preferences/models';

export interface CreateProductDto {
  barcode: string;
  name: string;
  brand?: string | null;
}

export interface ProductDto extends AuditedEntityDto<string> {
  barcode?: string;
  name?: string;
  brand?: string | null;
  imageUrl?: string | null;
  categories?: string[] | null;
  ingredientsText?: string | null;
  allergenTags?: string[] | null;
  nutriScore?: string | null;
  novaGroup?: number | null;
  externalDataUpdatedAt?: string | null;
}

export interface SaveExternalProductDto {
  barcode: string;
}

export interface SaveExternalProductResultDto {
  status?: ExternalProductLookupStatus;
  product?: ProductDto | null;
  alreadyExisted?: boolean;
  preferenceWarning?: PreferenceWarningDto | null;
}

export interface UpdateProductDto {
  barcode: string;
  name: string;
  brand?: string | null;
}
