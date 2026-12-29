using System.Diagnostics;
using SmartWarehouse.Models;
using SmartWarehouse.Services;
using SmartWarehouse.Utilities;

namespace SmartWarehouse.Workers;

/// <summary>
/// Rappresenta un operatore (consumatore concorrente) che preleva pacchi dal buffer
/// e li smista utilizzando il pool unico di postazioni.
/// Non riceve il token di cancellazione dei produttori per assicurare il completo draining della coda.
/// </summary>
public sealed class OperatorWorker
{
    private readonly int _operatorId;
    private readonly PackageBuffer _buffer;
    private readonly ISortingStationPool _sortingPool;
    private readonly ISimulationStats _stats;
    private readonly ConsoleLogger _logger;
    private readonly SimulationConfig _config;

    public OperatorWorker(
        int operatorId,
        PackageBuffer buffer,
        ISortingStationPool sortingPool,
        ISimulationStats stats,
        ConsoleLogger logger,
        SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(sortingPool);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(config);

        _operatorId = operatorId;
        _buffer = buffer;
        _sortingPool = sortingPool;
        _stats = stats;
        _logger = logger;
        _config = config;
    }

    /// <summary>
    /// Continua a prelevare e smistare pacchi finché il buffer non è sia chiuso sia completamente vuoto.
    /// </summary>
    public async Task RunAsync()
    {
        await foreach (Package package in _buffer.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                TimeSpan queueWait = Stopwatch.GetElapsedTime(package.EnqueuedTimestamp);
                int sortDelayMs = GetRandomDelayMs(_config.MinSortDelayMs, _config.MaxSortDelayMs);

                SortingSlotResult slotResult = await _sortingPool
                    .ExecuteWithSlotAsync(() => sortDelayMs > 0
                        ? Task.Delay(sortDelayMs)
                        : Task.CompletedTask)
                    .ConfigureAwait(false);

                _stats.RecordSorted(
                    package.EntranceId,
                    _operatorId,
                    queueWait,
                    slotResult.WaitDuration,
                    slotResult.ServiceDuration);

                _logger.LogEvent(
                    $"Operatore {_operatorId}: pacco #{package.Id} (Ingr. {package.EntranceId}) smistato " +
                    $"[coda: {queueWait.TotalMilliseconds:F0} ms, postazione: {slotResult.WaitDuration.TotalMilliseconds:F0} ms, " +
                    $"lavoro: {slotResult.ServiceDuration.TotalMilliseconds:F0} ms].");
            }
            catch (Exception ex)
            {
                // Registra l'errore così nessun pacco prelevato scompare silenziosamente dall'invariante.
                _stats.RecordFailed(package.EntranceId, _operatorId);
                _logger.LogError(
                    $"Operatore {_operatorId}: errore durante lo smistamento del pacco #{package.Id} - {ex.Message}");
            }
        }
    }

    private static int GetRandomDelayMs(int minMs, int maxMs) =>
        minMs == maxMs ? minMs : Random.Shared.Next(minMs, maxMs + 1);
}
