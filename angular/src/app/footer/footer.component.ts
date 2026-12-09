import { ChangeDetectionStrategy, Component } from '@angular/core';
import { LocalizationPipe } from '@abp/ng.core';

/**
 * Pie de la aplicación (reemplaza al de LeptonX).
 *
 * TP final (F1-2, regla de negocio 1): en vez de los enlaces de Lepton y Volosoft
 * muestra en todas las pantallas la fuente de los datos de productos (Open Food Facts)
 * y el aviso de que la información no es consejo médico.
 *
 * Ajuste para celulares (hasta 767 px): LeptonX deja la barra inferior fija y flotando
 * 72 px sobre el borde, y tapaba el contenido de todas las pantallas. En ese ancho el pie
 * pasa a ser parte de la página (queda al final del contenido) y sus textos se apilan.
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
  styles: [
    `
      @media only screen and (max-width: 767px) {
        :host .lpx-footbar-container {
          position: static;
          box-shadow: none;
        }

        :host .lpx-footbar {
          flex-direction: column;
          border-radius: 0;
          padding: 0.25rem 0;
        }

        :host .lpx-footbar-solo-links {
          flex-direction: column;
        }

        :host .lpx-footbar-copyright,
        :host .lpx-footbar-solo-links a,
        :host .lpx-footbar-solo-links span {
          border-left: 0;
          line-height: 1.4;
          padding: 0.25rem 1rem;
        }
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.Eager,
  imports: [LocalizationPipe],
})
export class FooterComponent {
  currentYear = new Date().getFullYear();
}
