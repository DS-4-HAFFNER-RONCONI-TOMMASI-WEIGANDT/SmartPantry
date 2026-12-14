import type { PantryWarningDto } from './models';
import { RestService, Rest } from '@abp/ng.core';
import type { ListResultDto } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class PantryWarningService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  getMyActiveList = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<PantryWarningDto>>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/pantry-warning/my-active-list',
    },
    { apiName: this.apiName,...config });
}