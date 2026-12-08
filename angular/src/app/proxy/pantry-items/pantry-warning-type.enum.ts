import { mapEnumToOptions } from '@abp/ng.core';

export enum PantryWarningType {
  Expiration = 1,
}

export const pantryWarningTypeOptions = mapEnumToOptions(PantryWarningType);
