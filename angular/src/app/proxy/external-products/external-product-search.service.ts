import type { ExternalProductSearchResultDto, ExternalProductTextSearchDto } from './models';
import { RestService, Rest } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class ExternalProductSearchService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  search = (input: ExternalProductTextSearchDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, ExternalProductSearchResultDto>({
      method: 'POST',
      headers: { Accept: 'application/json' },
      url: '/api/app/external-product-search/search',
      body: input,
    },
    { apiName: this.apiName,...config });
}