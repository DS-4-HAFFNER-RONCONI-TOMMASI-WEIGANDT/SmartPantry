import { mapEnumToOptions } from '@abp/ng.core';

export enum PreferenceCheckStatus {
  NoPreferences = 0,
  NoMatch = 1,
  Match = 2,
  NotVerifiable = 3,
}

export const preferenceCheckStatusOptions = mapEnumToOptions(PreferenceCheckStatus);
