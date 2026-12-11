using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TP04.ExternalProducts;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Modularity;

namespace TP04;

[DependsOn(
    typeof(TP04ApplicationModule),
    typeof(TP04DomainTestModule)
)]
public class TP04ApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // TP08: el worker periódico no se arranca en las pruebas. La regla se prueba
        // llamando directamente a ExpirationWarningManager con una fecha fija, así
        // la suite (y CI) no espera ningún temporizador.
        Configure<AbpBackgroundWorkerOptions>(options =>
        {
            options.IsEnabled = false;
        });

        // TP final (RF-08): el cliente real de Open Food Facts solo se registra en el
        // Host. Las pruebas usan un mock de NSubstitute (sin Internet): cada prueba lo
        // pide con GetRequiredService<IExternalProductCatalogClient>() y le dice qué
        // devolver. Sin este registro, ProductAppService (que usa ExternalCatalogGateway)
        // no se podría crear en ninguna prueba.
        context.Services.AddSingleton(Substitute.For<IExternalProductCatalogClient>());
    }
}
