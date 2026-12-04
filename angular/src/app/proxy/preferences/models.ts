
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
