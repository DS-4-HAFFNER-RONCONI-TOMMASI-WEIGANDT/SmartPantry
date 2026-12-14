import { ExternalProductLookupStatus } from '../../proxy/external-products';

/**
 * TP final (RF-08): texto que se muestra cuando no se pudo guardar un producto
 * de Open Food Facts. Lo usan el detalle externo y el modal "Agregar a mi despensa",
 * así los dos avisan lo mismo para cada estado que devuelve el servidor.
 */
export function notSavedMessageKey(status: ExternalProductLookupStatus | undefined): string {
  switch (status) {
    case ExternalProductLookupStatus.NotFound:
      return '::ProductSave:NotFound';
    case ExternalProductLookupStatus.RateLimited:
      return '::ProductSave:RateLimited';
    default:
      return '::ProductSave:Unavailable';
  }
}
