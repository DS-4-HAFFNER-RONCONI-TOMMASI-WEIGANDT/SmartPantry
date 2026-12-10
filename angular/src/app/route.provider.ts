import { RoutesService, eLayoutType } from '@abp/ng.core';
import { eThemeSharedRouteNames } from '@abp/ng.theme.shared';
import { inject, provideAppInitializer } from '@angular/core';
export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
  }),
];
function configureRoutes() {
  const routes = inject(RoutesService);
  routes.add([
      {
        path: '/',
        name: '::Menu:Home',
        iconClass: 'fas fa-home',
        order: 1,
        layout: eLayoutType.application,
      },
      {
        // TP final F1-4: "Buscar productos", justo después de Inicio. El path coincide
        // con la ruta 'products/search' de app.routes.ts.
        path: '/products/search',
        name: '::Menu:ProductSearch',
        iconClass: 'fas fa-search',
        order: 2,
        layout: eLayoutType.application,
      },
      {
        path: '/books',
        name: '::Menu:Books',
        iconClass: 'fas fa-book',
        layout: eLayoutType.application,
        requiredPolicy: 'TP04.Books',
      },
      {
        path: '/authors',
        name: '::Menu:Authors',
        iconClass: 'fas fa-user-edit',
        layout: eLayoutType.application,
        requiredPolicy: 'TP04.Authors',
      },
      {
        // TP10: el nombre es una clave de localización y el path coincide con la
        // ruta 'pantry' de app.routes.ts. Registrar el menú no crea la ruta.
        path: '/pantry',
        name: '::Menu:Pantry',
        iconClass: 'fas fa-carrot',
        order: 3,
        layout: eLayoutType.application,
      },
      {
        // TP final (RF-03): coincide con la ruta 'preferences' de app.routes.ts.
        path: '/preferences',
        name: '::Menu:Preferences',
        iconClass: 'fas fa-sliders-h',
        order: 4,
        layout: eLayoutType.application,
      },
      {
        // TP final (RF-02): coincide con la ruta 'profile/photo' de app.routes.ts.
        path: '/profile/photo',
        name: '::Menu:ProfilePhoto',
        iconClass: 'fas fa-user-circle',
        order: 5,
        layout: eLayoutType.application,
      },
      {
        // TP final (HU-05): dentro de "Administración". El path coincide con la ruta
        // 'admin/metrics' y requiredPolicy también lo usa el permissionGuard.
        path: '/admin/metrics',
        name: '::Menu:IntegrationMetrics',
        parentName: eThemeSharedRouteNames.Administration,
        iconClass: 'fas fa-chart-bar',
        order: 10,
        layout: eLayoutType.application,
        requiredPolicy: 'TP04.IntegrationMetrics',
      },
      {
        // TP final (HU-05): coincide con la ruta 'admin/products' de app.routes.ts.
        path: '/admin/products',
        name: '::Menu:AdminProducts',
        parentName: eThemeSharedRouteNames.Administration,
        iconClass: 'fas fa-box',
        order: 11,
        layout: eLayoutType.application,
        requiredPolicy: 'TP04.Products.Manage',
      },
  ]);
}
