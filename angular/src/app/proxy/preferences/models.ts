import type { PreferenceCheckStatus } from './preference-check-status.enum';

export interface PreferenceWarningDto {
  status?: PreferenceCheckStatus;
  matchedAllergens?: string[];
  matchedIngredients?: string[];
  showAlerts?: boolean;
}

export interface ProfilePhotoDto {
  photoUrl?: string | null;
}

export interface UpdateProfilePhotoDto {
  photoUrl?: string | null;
}

export interface UpdateUserPreferenceDto {
  watchedAllergens: string[];
  watchedIngredients: string[];
  showAlerts?: boolean;
}

export interface UserPreferenceDto {
  watchedAllergens?: string[];
  watchedIngredients?: string[];
  showAlerts?: boolean;
}
