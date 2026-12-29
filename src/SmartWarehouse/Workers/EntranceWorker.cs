using System.Diagnostics;
using SmartWarehouse.Models;
using SmartWarehouse.Services;
using SmartWarehouse.Utilities;

namespace SmartWarehouse.Workers;

/// <summary>
/// Rappresenta un ingresso (produttore concorrente) che genera pacchi fino
/// all'annullamento del token dei produttori.
/// </summary>
public sealed class EntranceWorker
{
    private readonly int _entranceId;
    private readonly PackageBuffer _buffer;
    private readonly ISimulationStats _stats;
    private readonly ConsoleLogger _logger;
    private readonly SimulationConfig _config;
    private readonly Action _onPackageLimitReached;

    public EntranceWorker(
        int entranceId,
        PackageBuffer buffer,
        ISimulationStats stats,
        ConsoleLogger logger,
        SimulationConfig config,
        Action onPackageLimitReached)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(onPackageLimitReached);

        _entranceId = entranceId;
        _buffer = buffer;
        _stats = stats;
        _logger = logger;
        _config = config;
        _onPackageLimitReached = onPackageLimitReached;
    }

    /// <summary>
    /// Esegue il ciclo di produzione finché <paramref name="producerToken"/> non richiede l'arresto.
    /// </summary>
    public async Task RunAsync(CancellationToken producerToken)
    {
        while (!producerToken.IsCancellationRequested)
        {
            int delayMs = GetRandomDelayMs(_config.MinProduceDelayMs, _config.MaxProduceDelayMs);

            if (delayMs > 0)
            {
                try
                {
                    await Task.Delay(delayMs, producerToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            if (!_stats.TryReservePackageId(_config.MaxPackages, out int packageId))
            {
                _onPackageLimitReached();
                break;
            }

            Package package = new(packageId, _entranceId, Stopwatch.GetTimestamp());

            // Il flag locale garantisce mutua esclusione rigorosa tra Enqueued e CancelledBeforeEnqueue:
            // se EnqueueAsync lancia un'eccezione prima di completarsi, il pacco non è entrato nel buffer.
            bool enqueued = false;
            try
            {
                await _buffer.EnqueueAsync(package, producerToken).ConfigureAwait(false);
                enqueued = true;
                _stats.RecordEnqueued();
                _logger.LogEvent($"Ingresso {_entranceId}: pacco #{packageId} accodato.");
            }
            catch (OperationCanceledException)
            {
                if (!enqueued)
                {
                    _stats.RecordCancelledBeforeEnqueue();
                }

                _logger.LogEvent($"Ingresso {_entranceId}: pacco #{packageId} annullato prima dell'accodamento.");
                break;
            }
            catch (Exception ex)
            {
                if (!enqueued)
                {
                    _stats.RecordCancelledBeforeEnqueue();
                }

                _logger.LogError($"Ingresso {_entranceId}: errore sul pacco #{packageId} - {ex.Message}");
                break;
            }
        }
    }

    private static int GetRandomDelayMs(int minMs, int maxMs) =>
        minMs == maxMs ? minMs : Random.Shared.Next(minMs, maxMs + 1);
}
