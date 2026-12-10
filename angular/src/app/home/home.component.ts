import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService, LocalizationPipe } from '@abp/ng.core';

/**
 * Página de inicio de SmartPantry.
 *
 * TP final (F1-4): reemplaza la bienvenida de plantilla de ABP por una portada simple
 * con accesos a "Buscar productos" y "Mi despensa". Sin sesión, ofrece iniciar sesión.
 * Los accesos solo navegan: cada pantalla y el backend vuelven a exigir la sesión.
 */
@Component({
  selector: 'app-home',
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  changeDetection: ChangeDetectionStrategy.Eager,
  imports: [LocalizationPipe, RouterLink],
})
export class HomeComponent {
  private authService = inject(AuthService);

  get hasLoggedIn(): boolean {
    return this.authService.isAuthenticated;
  }

  login() {
    this.authService.navigateToLogin();
  }
}
