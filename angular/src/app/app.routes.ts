import { authGuard, permissionGuard } from '@abp/ng.core';
import { Routes } from '@angular/router';
export const APP_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./home/home.component').then(c => c.HomeComponent),
  },
  {
    path: 'account',
    loadChildren: () => import('@abp/ng.account').then(c => c.createRoutes()),
  },
  {
    path: 'identity',
    loadChildren: () => import('@abp/ng.identity').then(c => c.createRoutes()),
  },
  {
    path: 'tenant-management',
    loadChildren: () => import('@abp/ng.tenant-management').then(c => c.createRoutes()),
  },
  {
    path: 'setting-management',
    loadChildren: () => import('@abp/ng.setting-management').then(c => c.createRoutes()),
  },
  {
    path: 'books',
    loadComponent: () => import('./book/book.component').then(c => c.BookComponent),
    canActivate: [authGuard, permissionGuard],
  },
  {
    path: 'authors',
    loadComponent: () => import('./author/author.component').then(c => c.AuthorComponent),
    canActivate: [authGuard, permissionGuard],
  },
  {
    // TP10 (RF-11): "Mi despensa". Sólo pide sesión (authGuard): sin sesión redirige
    // al login de ABP. No usa permissionGuard porque cualquier usuario autenticado
    // administra su propia despensa; el aislamiento por usuario lo hace el servidor.
    path: 'pantry',
    loadComponent: () => import('./pantry/pantry.component').then(c => c.PantryComponent),
    canActivate: [authGuard],
  },
  {
    // TP final F1-2 (RF-07): detalle de un producto de Open Food Facts por código de
    // barras. Solo pide sesión (authGuard); el backend vuelve a exigir [Authorize].
    path: 'products/external/:barcode',
    loadComponent: () =>
      import('./products/external-product-detail/external-product-detail.component').then(
        c => c.ExternalProductDetailComponent,
      ),
    canActivate: [authGuard],
  },
  {
    // TP final (RF-03): "Mis preferencias". Igual que 'pantry': solo pide sesión.
    // Las preferencias son siempre las del usuario actual (lo decide el servidor).
    path: 'preferences',
    loadComponent: () =>
      import('./preferences/preferences.component').then(c => c.PreferencesComponent),
    canActivate: [authGuard],
  },
  {
    // TP final (RF-02): "Mi foto de perfil". Solo pide sesión: la foto es siempre la
    // del usuario actual (lo decide el servidor).
    path: 'profile/photo',
    loadComponent: () =>
      import('./profile-photo/profile-photo.component').then(c => c.ProfilePhotoComponent),
    canActivate: [authGuard],
  },
  {
    // TP final F1-4 (RF-05 / RF-06): buscar productos en Open Food Facts por código o texto.
    path: 'products/search',
    loadComponent: () =>
      import('./products/product-search/product-search.component').then(c => c.ProductSearchComponent),
    canActivate: [authGuard],
  },
  {
    // TP final (HU-05): métricas de la integración externa, solo para administradores.
    // permissionGuard toma el permiso (requiredPolicy) de la entrada de menú con el
    // mismo path en route.provider.ts.
    path: 'admin/metrics',
    loadComponent: () =>
      import('./admin/integration-metrics/integration-metrics.component').then(
        c => c.IntegrationMetricsComponent,
      ),
    canActivate: [authGuard, permissionGuard],
  },
  {
    // TP final (HU-05): productos internos y su auditoría, solo para administradores.
    // El permiso sale de la entrada de menú, igual que en 'admin/metrics'.
    path: 'admin/products',
    loadComponent: () =>
      import('./admin/products/admin-products.component').then(c => c.AdminProductsComponent),
    canActivate: [authGuard, permissionGuard],
  },
];