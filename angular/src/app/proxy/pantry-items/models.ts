import type { AuditedEntityDto, EntityDto, PagedAndSortedResultRequestDto } from '@abp/ng.core';
import type { PantryItemStatus } from './pantry-item-status.enum';
import type { PantryItemExpirationState } from './pantry-item-expiration-state.enum';
import type { PreferenceWarningDto } from '../preferences/models';
import type { PantryWarningType } from './pantry-warning-type.enum';

export interface CreatePantryItemDto extends PantryItemDetailsDto {
  productId: string;
}

export interface GetPantryItemListDto extends PagedAndSortedResultRequestDto {
  status?: PantryItemStatus | null;
}

export interface PantryItemDetailsDto {
  quantity?: number | null;
  unit?: string | null;
  expirationDate?: string | null;
}

export interface PantryItemDto extends AuditedEntityDto<string> {
  productId?: string;
  productName?: string;
  productBrand?: string | null;
  quantity?: number | null;
  unit?: string | null;
  note?: string | null;
  expirationDate?: string | null;
  status?: PantryItemStatus;
  expirationState?: PantryItemExpirationState;
  preferenceWarning?: PreferenceWarningDto | null;
}

export interface PantryWarningDto extends EntityDto<string> {
  pantryItemId?: string;
  productName?: string;
  type?: PantryWarningType;
  expirationDate?: string;
  isExpired?: boolean;
}

export interface UpdatePantryItemDto extends PantryItemDetailsDto {
}

export interface UpdatePantryItemNoteDto {
  note?: string | null;
}
