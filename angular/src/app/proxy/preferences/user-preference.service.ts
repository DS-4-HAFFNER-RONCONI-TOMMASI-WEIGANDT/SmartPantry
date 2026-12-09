import type { ProfilePhotoDto, UpdateProfilePhotoDto, UpdateUserPreferenceDto, UserPreferenceDto } from './models';
import { RestService, Rest } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class UserPreferenceService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  getAvailableAllergens = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, string[]>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/user-preference/available-allergens',
    },
    { apiName: this.apiName,...config });
  

  getMine = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, UserPreferenceDto>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/user-preference/mine',
    },
    { apiName: this.apiName,...config });
  

  getMyPhoto = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, ProfilePhotoDto>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/user-preference/my-photo',
    },
    { apiName: this.apiName,...config });
  

  updateMine = (input: UpdateUserPreferenceDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, UserPreferenceDto>({
      method: 'PUT',
      headers: { Accept: 'application/json' },
      url: '/api/app/user-preference/mine',
      body: input,
    },
    { apiName: this.apiName,...config });
  

  updateMyPhoto = (input: UpdateProfilePhotoDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, ProfilePhotoDto>({
      method: 'PUT',
      headers: { Accept: 'application/json' },
      url: '/api/app/user-preference/my-photo',
      body: input,
    },
    { apiName: this.apiName,...config });
}