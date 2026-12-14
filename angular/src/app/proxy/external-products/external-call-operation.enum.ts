import { mapEnumToOptions } from '@abp/ng.core';

export enum ExternalCallOperation {
  BarcodeLookup = 1,
  TextSearch = 2,
}

export const externalCallOperationOptions = mapEnumToOptions(ExternalCallOperation);
