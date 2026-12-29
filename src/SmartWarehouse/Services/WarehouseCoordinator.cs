using System.Diagnostics;
using SmartWarehouse.Models;
using SmartWarehouse.Utilities;
using SmartWarehouse.Workers;

namespace SmartWarehouse.Services;

/// <summary>
/// Orchestratore della simulazione SmartWarehouse.
/// Separa il ciclo di vita dei produttori (<c>producerCts</c>) da quello dei consumatori,
/// garantendo la chiusura ordinata del buffer e lo svuotamento completo dei pacchi già accodati.
/// </summary>
public sealed class WarehouseCoordinator
{
    private const int UnsetShutdownReason = -1;

    private readonly SimulationConfig _config;
    private readonly ConsoleLogger _logger;
    private int _shutdownReason = UnsetShutdownReason;

    public WarehouseCoordinator(SimulationConfig config, ConsoleLogger logger)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(logger);

        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// Esegue la simulazione completa e restituisce il report finale al termine dello svuotamento.
    /// </summary>
    public async Task<SimulationReport> RunAsync(CancellationToken externalStopToken = default)
    {
        _config.Validate();
        Volatile.Write(ref _shutdownReason, UnsetShutdownReason);
        _logger.ResetClock();

        // Timer dedicato per la durata massima opzionale.
        using CancellationTokenSource? durationCts = _config.MaxDuration.HasValue
            ? new CancellationTokenSource(_config.MaxDuration.Value)
            : null;

        // Il token dei produttori si attiva alla prima condizione tra Ctrl+C, durata massima o limite pacchi.
        // Gli operatori NON ricevono questo token per poter completare lo svuotamento della coda.
        using CancellationTokenSource producerCts = durationCts is not null
            ? CancellationTokenSource.CreateLinkedTokenSource(externalStopToken, durationCts.Token)
            : CancellationTokenSource.CreateLinkedTokenSource(externalStopToken);

        using CancellationTokenRegistration userCancelRegistration = externalStopToken.Register(
            () => TrySetShutdownReason(ShutdownReason.UserCancelled));

        using CancellationTokenRegistration durationCancelRegistration = durationCts is not null
            ? durationCts.Token.Register(() => TrySetShutdownReason(ShutdownReason.DurationLimitReached))
            : default;

        SimulationStats stats = new();
        PackageBuffer buffer = new(_config.BufferCapacity, stats);
        using SortingStationPool sortingPool = new(_config.SortingCapacity);

        LogStartupSummary();
        Stopwatch stopwatch = Stopwatch.StartNew();

        // Avvia prima gli operatori così il buffer inizia subito a essere drenato.
        Task[] consumerTasks = new Task[_config.OperatorCount];
        for (int i = 0; i < _config.OperatorCount; i++)
        {
            OperatorWorker operatorWorker = new(
                operatorId: i + 1,
                buffer,
                sortingPool,
                stats,
                _logger,
                _config);

            consumerTasks[i] = operatorWorker.RunAsync();
        }

        // Poi avvia gli ingressi collegandoli esclusivamente al token di stop della produzione.
        Task[] producerTasks = new Task[_config.EntranceCount];
        for (int i = 0; i < _config.EntranceCount; i++)
        {
            EntranceWorker entranceWorker = new(
                entranceId: i + 1,
                buffer,
                stats,
                _logger,
                _config,
                onPackageLimitReached: () =>
                {
                    TrySetShutdownReason(ShutdownReason.PackageLimitReached);
                    producerCts.Cancel();
                });

            producerTasks[i] = entranceWorker.RunAsync(producerCts.Token);
        }

        try
        {
            await Task.WhenAll(producerTasks).ConfigureAwait(false);
        }
        finally
        {
            // Chiusura lato scrittura garantita SOLO dopo il completamento di tutti i produttori:
            // previene sia la perdita di pacchi sia il deadlock di consumatori appesi in attesa.
            buffer.Complete();
        }

        _logger.LogInfo("Ingressi fermati e buffer chiuso. Svuotamento dei pacchi residui in corso...");

        // Attende lo svuotamento completo del buffer da parte degli operatori (graceful draining).
        await Task.WhenAll(consumerTasks).ConfigureAwait(false);

        stopwatch.Stop();
        ShutdownReason finalReason = GetFinalShutdownReason();
        _logger.LogInfo("Simulazione terminata: tutti i pacchi accodati sono stati elaborati.");

        return stats.BuildReport(finalReason, stopwatch.Elapsed);
    }

    private void TrySetShutdownReason(ShutdownReason reason)
    {
        // CompareExchange registra atomicamente solo la PRIMA causa di stop,
        // evitando race condition se due eventi (es. timeout e Ctrl+C) coincidono.
        if (Interlocked.CompareExchange(ref _shutdownReason, (int)reason, UnsetShutdownReason) == UnsetShutdownReason)
        {
            _logger.LogInfo($"Arresto produzione attivato: {FormatShutdownReason(reason)}.");
        }
    }

    private ShutdownReason GetFinalShutdownReason()
    {
        int raw = Volatile.Read(ref _shutdownReason);
        return raw == UnsetShutdownReason ? ShutdownReason.PackageLimitReached : (ShutdownReason)raw;
    }

    private void LogStartupSummary()
    {
        string limitPackages = _config.MaxPackages.HasValue ? _config.MaxPackages.Value.ToString() : "nessuno";
        string limitDuration = _config.MaxDuration.HasValue ? $"{_config.MaxDuration.Value.TotalSeconds:0.#} s" : "nessuna";

        _logger.LogInfo(
            $"Avvio simulazione: {_config.EntranceCount} ingressi, {_config.OperatorCount} operatori, " +
            $"buffer={_config.BufferCapacity} (Wait), postazioni K={_config.SortingCapacity}, " +
            $"limite pacchi={limitPackages}, durata max={limitDuration}.");
        _logger.LogInfo("Premi Ctrl+C in qualsiasi momento per avviare il graceful shutdown.");
    }

    private static string FormatShutdownReason(ShutdownReason reason) => reason switch
    {
        ShutdownReason.PackageLimitReached => "limite massimo pacchi raggiunto",
        ShutdownReason.DurationLimitReached => "durata massima di produzione scaduta",
        ShutdownReason.UserCancelled => "interruzione utente (Ctrl+C)",
        _ => reason.ToString()
    };
}
