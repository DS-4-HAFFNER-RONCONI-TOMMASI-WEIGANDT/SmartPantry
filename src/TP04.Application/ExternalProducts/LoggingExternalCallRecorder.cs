using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TP04.IntegrationMetrics;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Uow;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (HU-05): implementación de <see cref="IExternalCallRecorder"/>.
/// Escribe un log estructurado y guarda el registro en la tabla ExternalApiCallLogs,
/// que alimenta las métricas del administrador. Regla de negocio 5: solo operación,
/// resultado, duración y momento; sin datos del usuario ni del pedido.
///
/// ABP la registra sola como IExternalCallRecorder (ITransientDependency).
/// </summary>
public class LoggingExternalCallRecorder : IExternalCallRecorder, ITransientDependency
{
    private readonly ILogger<LoggingExternalCallRecorder> _logger;
    private readonly IRepository<ExternalApiCallLog, Guid> _callLogRepository;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public LoggingExternalCallRecorder(
        ILogger<LoggingExternalCallRecorder> logger,
        IRepository<ExternalApiCallLog, Guid> callLogRepository,
        IGuidGenerator guidGenerator,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _logger = logger;
        _callLogRepository = callLogRepository;
        _guidGenerator = guidGenerator;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task RecordAsync(ExternalCallRecord record)
    {
        try
        {
            _logger.LogInformation(
                "Llamada externa {Operation}: {Outcome} en {DurationMs} ms ({OccurredAt:O})",
                record.Operation,
                record.Outcome,
                record.DurationMs,
                record.OccurredAt);

            // Unidad de trabajo propia (requiresNew), como en ExpirationWarningWorker:
            // tiene su propio DbContext. Si el guardado falla, el registro se descarta
            // con ese DbContext y no vuelve a fallar cuando se completa la unidad de
            // trabajo de la consulta del usuario, que está fuera de este try.
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
            {
                await _callLogRepository.InsertAsync(new ExternalApiCallLog(
                    _guidGenerator.Create(),
                    record.Operation,
                    record.Outcome,
                    record.DurationMs,
                    record.OccurredAt));

                await uow.CompleteAsync();
            }
        }
        catch (Exception ex)
        {
            // Las métricas nunca rompen la consulta del usuario: se pierde este
            // registro, queda el aviso en el log y la búsqueda sigue normalmente.
            try
            {
                _logger.LogWarning(ex, "No se pudo registrar la llamada externa {Operation}", record.Operation);
            }
            catch (Exception)
            {
                // Si también falla el log, no queda nada más por hacer: no se propaga.
            }
        }
    }
}
