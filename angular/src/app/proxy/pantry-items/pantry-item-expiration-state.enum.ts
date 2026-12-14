import { mapEnumToOptions } from '@abp/ng.core';

export enum PantryItemExpirationState {
  NoDate = 0,
  Ok = 1,
  ExpiringSoon = 2,
  Expired = 3,
}

export const pantryItemExpirationStateOptions = mapEnumToOptions(PantryItemExpirationState);
