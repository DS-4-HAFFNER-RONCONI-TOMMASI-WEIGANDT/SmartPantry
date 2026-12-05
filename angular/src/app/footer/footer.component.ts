import { ChangeDetectionStrategy, Component } from '@angular/core';
import { LocalizationPipe } from '@abp/ng.core';

/**
 * Pie de la aplicación (reemplaza al de LeptonX).
 *
 * TP final (F1-2, regla de negocio 1): en vez de los enlaces de Lepton y Volosoft
 * muestra en todas las pantallas la fuente de los datos de productos (Open Food Facts)
 * y el aviso de que la información no es consejo médico.
 */
@Component({
  selector: 'abp-footer',
  template: `
    <div class="lpx-footbar-container end-0">
      <div class="lpx-footbar">
        <div class="lpx-footbar-copyright">
          <span>{{ currentYear }} © SmartPantry</span>
        </div>
        <div class="lpx-footbar-solo-links small" data-test="footer-legend">
          <a href="https://world.openfoodfacts.org/" target="_blank" rel="noopener">
            {{ '::ExternalProduct:SourceLegend' | abpLocalization }}
          </a>
          <span>{{ '::ExternalProduct:MedicalDisclaimer' | abpLocalization }}</span>
        </div>
      </div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  imports: [LocalizationPipe],
})
export class FooterComponent {
  currentYear = new Date().getFullYear();
}
