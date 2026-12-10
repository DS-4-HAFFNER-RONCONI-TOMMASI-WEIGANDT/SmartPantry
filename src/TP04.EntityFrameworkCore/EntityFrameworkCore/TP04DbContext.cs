using Microsoft.EntityFrameworkCore;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using TP04.Authors;
using TP04.Books;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.BlobStoring.Database.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.TenantManagement;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using TP04.Products;
using TP04.PantryItems;
using TP04.IntegrationMetrics;
using TP04.Preferences;

namespace TP04.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ITenantManagementDbContext))]
[ConnectionStringName("Default")]
public class TP04DbContext :
    AbpDbContext<TP04DbContext>,
    ITenantManagementDbContext,
    IIdentityDbContext
{
    /* Add DbSet properties for your Aggregate Roots / Entities here. */

    public DbSet<Author> Authors { get; set; }

    public DbSet<Book> Books { get; set; }

    public DbSet<Product> Products { get; set; } // <-- Tabla de Products agregada

    // TP08: modelo mínimo de despensa + advertencias de vencimiento (RF-15)
    public DbSet<PantryItem> PantryItems { get; set; }

    public DbSet<PantryWarning> PantryWarnings { get; set; }

    // HU-05: registro de llamadas al catálogo externo para las métricas.
    public DbSet<ExternalApiCallLog> ExternalApiCallLogs { get; set; }

    // TP final (RF-03): preferencias alimentarias, una fila por usuario.
    public DbSet<UserPreference> UserPreferences { get; set; }

    #region Entities from the modules

    /* Notice: We only implemented IIdentityProDbContext and ISaasDbContext
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityProDbContext and ISaasDbContext.
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    // Identity
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    // Tenant Management
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantConnectionString> TenantConnectionStrings { get; set; }

    #endregion

    public TP04DbContext(DbContextOptions<TP04DbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureFeatureManagement();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureTenantManagement();
        builder.ConfigureBlobStoring();

        builder.Entity<Author>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "Authors",
                TP04Consts.DbSchema);
            b.ConfigureByConvention(); //auto configure for the base class props
            b.Property(x => x.Name).IsRequired().HasMaxLength(AuthorConsts.MaxNameLength);
            b.Property(x => x.ShortBio).HasMaxLength(AuthorConsts.MaxShortBioLength);
        });

        builder.Entity<Book>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "Books",
                TP04Consts.DbSchema);
            b.ConfigureByConvention(); //auto configure for the base class props
            b.Property(x => x.Name).IsRequired().HasMaxLength(128);
            b.HasOne<Author>().WithMany().HasForeignKey(x => x.AuthorId).IsRequired();
        });

        /* Configure your own tables/entities inside here */

        builder.Entity<Product>(b =>
        {
            // Usamos el prefijo para ser consistentes con Author y Book
            b.ToTable(TP04Consts.DbTablePrefix + "Products", TP04Consts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.Barcode)
                .IsRequired()
                .HasMaxLength(ProductConsts.MaxBarcodeLength);

            b.HasIndex(x => x.Barcode).IsUnique();

            b.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(ProductConsts.MaxNameLength);

            b.Property(x => x.Brand)
                .HasMaxLength(ProductConsts.MaxBrandLength);

            // TP final (RF-07 / RF-08): datos externos guardados desde Open Food Facts.
            // Todos opcionales (null = no informado, RF-09); largos desde ProductConsts.
            b.Property(x => x.ImageUrl)
                .HasMaxLength(ProductConsts.MaxImageUrlLength);

            b.Property(x => x.Categories)
                .HasMaxLength(ProductConsts.MaxCategoriesLength);

            b.Property(x => x.IngredientsText)
                .HasMaxLength(ProductConsts.MaxIngredientsTextLength);

            b.Property(x => x.AllergenTags)
                .HasMaxLength(ProductConsts.MaxAllergenTagsLength);

            b.Property(x => x.NutriScore)
                .HasMaxLength(ProductConsts.NutriScoreLength);

            b.Property(x => x.NovaGroup);

            b.Property(x => x.ExternalDataUpdatedAt);
        });

        // TP08: ítem de despensa (propietario, producto, estado, vencimiento). TP10: cantidad y unidad.
        builder.Entity<PantryItem>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "PantryItems", TP04Consts.DbSchema);
            b.ConfigureByConvention();

            // OwnerId referencia a AbpUsers pero, como recomienda ABP, sin FK hacia
            // las tablas de otro módulo (Identity): sólo se guarda el Id.
            b.Property(x => x.OwnerId).IsRequired();
            b.Property(x => x.Status).IsRequired();
            b.Property(x => x.ExpirationDate); // date, nullable

            // TP10 (RF-11): cantidad y unidad opcionales.
            b.Property(x => x.Quantity)
                .HasPrecision(PantryItemConsts.QuantityPrecision, PantryItemConsts.QuantityScale);
            b.Property(x => x.Unit)
                .HasMaxLength(PantryItemConsts.MaxUnitLength);

            // RF-14: nota privada opcional.
            b.Property(x => x.Note)
                .HasMaxLength(PantryItemConsts.MaxNoteLength);

            // Restrict: no se puede borrar un producto que está en alguna despensa.
            b.HasOne<Product>()
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => x.OwnerId);
            // Índice para la consulta del worker (ítems activos que vencen pronto).
            b.HasIndex(x => new { x.Status, x.ExpirationDate });
        });

        // TP08 / RF-15: advertencias de vencimiento.
        builder.Entity<PantryWarning>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "PantryWarnings", TP04Consts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.OwnerId).IsRequired();
            b.Property(x => x.Type).IsRequired();
            b.Property(x => x.ExpirationDate).IsRequired();
            b.Property(x => x.IsExpired).IsRequired();
            b.Property(x => x.IsActive).IsRequired();

            // Si se elimina el ítem, se eliminan sus advertencias.
            b.HasOne<PantryItem>()
                .WithMany()
                .HasForeignKey(x => x.PantryItemId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Clave lógica estable: una sola advertencia por ítem y tipo.
            // Aunque dos ejecuciones del worker se pisen, la base rechaza el duplicado.
            b.HasIndex(x => new { x.PantryItemId, x.Type }).IsUnique();

            b.HasIndex(x => x.OwnerId);
        });

        // HU-05 / regla de negocio 5: una fila por llamada externa, sin datos del
        // usuario ni de la búsqueda. Operation y Outcome se guardan como int.
        builder.Entity<ExternalApiCallLog>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "ExternalApiCallLogs", TP04Consts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.Operation).IsRequired();
            b.Property(x => x.Outcome).IsRequired();
            b.Property(x => x.DurationMs).IsRequired();
            b.Property(x => x.OccurredAt).IsRequired();

            // El resumen de métricas siempre filtra por rango de fechas.
            b.HasIndex(x => x.OccurredAt);
        });

        // TP final (RF-03): preferencias alimentarias del usuario.
        builder.Entity<UserPreference>(b =>
        {
            b.ToTable(TP04Consts.DbTablePrefix + "UserPreferences", TP04Consts.DbSchema);
            b.ConfigureByConvention();

            // Igual que en PantryItem: OwnerId es solo el Id del usuario, sin FK a Identity.
            b.Property(x => x.OwnerId).IsRequired();

            // Listas guardadas como texto separado por comas ("" = ninguna).
            b.Property(x => x.WatchedAllergens)
                .IsRequired()
                .HasMaxLength(UserPreferenceConsts.MaxWatchedAllergensLength);

            b.Property(x => x.WatchedIngredients)
                .IsRequired()
                .HasMaxLength(UserPreferenceConsts.MaxWatchedIngredientsLength);

            b.Property(x => x.ShowAlerts).IsRequired();

            // RF-02 (F3-4): se crea ahora para no necesitar otra migración.
            b.Property(x => x.ProfilePhotoUrl)
                .HasMaxLength(UserPreferenceConsts.MaxProfilePhotoUrlLength);

            // Una sola fila de preferencias por usuario (regla de negocio 3).
            b.HasIndex(x => x.OwnerId).IsUnique();
        });
    }
}