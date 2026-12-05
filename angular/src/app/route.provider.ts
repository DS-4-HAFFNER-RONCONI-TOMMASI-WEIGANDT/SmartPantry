import { RoutesService, eLayoutType } from '@abp/ng.core';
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
        order: 2,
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
  ]);
}
