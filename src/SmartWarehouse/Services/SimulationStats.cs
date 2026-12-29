using SmartWarehouse.Models;

namespace SmartWarehouse.Services;

/// <summary>
/// Raccoglitore thread-safe delle metriche di simulazione.
/// Usa <see cref="Interlocked"/> per contatori scalari lock-free e prenotazione ID,
/// e <see cref="Lock"/> (.NET 9/10) solo per aggiornare aggregati composti e dizionari
/// in sezioni critiche brevi, sincrone e prive di <c>await</c>.
/// </summary>
public sealed class SimulationStats : ISimulationStats
{
    private readonly Lock _aggregatesLock = new();

    // Contatori atomici lock-free (nessuna race condition su incrementi concorrenti).
    private int _generated;
    private int _enqueued;
    private int _sorted;
    private int _cancelledBeforeEnqueue;
    private int _failed;
    private int _backpressureEvents;

    // Aggregati composti e collezioni non thread-safe protetti da _aggregatesLock.
    private int _sortedAggregatedCount;
    private double _totalBackpressureWaitMs;
    private double _maxBackpressureWaitMs;
    private double _totalQueueWaitMs;
    private double _maxQueueWaitMs;
    private double _totalStationWaitMs;
    private double _maxStationWaitMs;
    private double _totalSortDurationMs;
    private readonly Dictionary<int, int> _packagesByEntrance = [];
    private readonly Dictionary<int, int> _packagesByOperator = [];

    public bool TryReservePackageId(int? maxPackages, out int packageId)
    {
        // Ciclo lock-free con CompareExchange: rende atomici controllo del limite
        // e assegnazione dell'ID univoco, eliminando ID duplicati e sforamenti di MaxPackages.
        while (true)
        {
            int current = Volatile.Read(ref _generated);
            if (maxPackages.HasValue && current >= maxPackages.Value)
            {
                packageId = 0;
                return false;
            }

            int next = current + 1;
            if (Interlocked.CompareExchange(ref _generated, next, current) == current)
            {
                packageId = next;
                return true;
            }
        }
    }

    public void RecordEnqueued() => Interlocked.Increment(ref _enqueued);

    public void RecordCancelledBeforeEnqueue() => Interlocked.Increment(ref _cancelledBeforeEnqueue);

    public void RecordBackpressure(TimeSpan waitDuration)
    {
        Interlocked.Increment(ref _backpressureEvents);
        double waitMs = waitDuration.TotalMilliseconds;

        lock (_aggregatesLock)
        {
            _totalBackpressureWaitMs += waitMs;
            if (waitMs > _maxBackpressureWaitMs)
            {
                _maxBackpressureWaitMs = waitMs;
            }
        }
    }

    public void RecordSorted(
        int entranceId,
        int operatorId,
        TimeSpan queueWait,
        TimeSpan stationWait,
        TimeSpan sortDuration)
    {
        Interlocked.Increment(ref _sorted);

        double queueWaitMs = queueWait.TotalMilliseconds;
        double stationWaitMs = stationWait.TotalMilliseconds;
        double sortDurationMs = sortDuration.TotalMilliseconds;

        // Sezione critica breve e sincrona per aggiornare in modo coerente somme, massimi e dizionari.
        lock (_aggregatesLock)
        {
            _sortedAggregatedCount++;
            _totalQueueWaitMs += queueWaitMs;
            if (queueWaitMs > _maxQueueWaitMs)
            {
                _maxQueueWaitMs = queueWaitMs;
            }

            _totalStationWaitMs += stationWaitMs;
            if (stationWaitMs > _maxStationWaitMs)
            {
                _maxStationWaitMs = stationWaitMs;
            }

            _totalSortDurationMs += sortDurationMs;

            IncrementDictionaryCounter(_packagesByEntrance, entranceId);
            IncrementDictionaryCounter(_packagesByOperator, operatorId);
        }
    }

    public void RecordFailed(int entranceId, int operatorId)
    {
        Interlocked.Increment(ref _failed);
    }

    public SimulationReport BuildReport(ShutdownReason reason, TimeSpan elapsed)
    {
        lock (_aggregatesLock)
        {
            int totalGenerated = Volatile.Read(ref _generated);
            int totalEnqueued = Volatile.Read(ref _enqueued);
            int totalSorted = Volatile.Read(ref _sorted);
            int totalCancelled = Volatile.Read(ref _cancelledBeforeEnqueue);
            int totalFailed = Volatile.Read(ref _failed);
            int backpressureEvents = Volatile.Read(ref _backpressureEvents);

            int sampleCount = _sortedAggregatedCount;
            double avgQueueWaitMs = sampleCount > 0 ? _totalQueueWaitMs / sampleCount : 0.0;
            double avgStationWaitMs = sampleCount > 0 ? _totalStationWaitMs / sampleCount : 0.0;
            double avgSortDurationMs = sampleCount > 0 ? _totalSortDurationMs / sampleCount : 0.0;
            double throughput = elapsed.TotalSeconds > 0 ? totalSorted / elapsed.TotalSeconds : 0.0;

            return new SimulationReport
            {
                ShutdownReason = reason,
                ElapsedDuration = elapsed,
                TotalGenerated = totalGenerated,
                TotalEnqueued = totalEnqueued,
                TotalSorted = totalSorted,
                TotalCancelledBeforeEnqueue = totalCancelled,
                TotalFailed = totalFailed,
                BackpressureEvents = backpressureEvents,
                TotalBackpressureWaitMs = _totalBackpressureWaitMs,
                MaxBackpressureWaitMs = _maxBackpressureWaitMs,
                AvgQueueWaitMs = avgQueueWaitMs,
                MaxQueueWaitMs = _maxQueueWaitMs,
                AvgStationWaitMs = avgStationWaitMs,
                MaxStationWaitMs = _maxStationWaitMs,
                AvgSortDurationMs = avgSortDurationMs,
                ThroughputPackagesPerSecond = throughput,
                PackagesByEntrance = new Dictionary<int, int>(_packagesByEntrance),
                PackagesByOperator = new Dictionary<int, int>(_packagesByOperator)
            };
        }
    }

    private static void IncrementDictionaryCounter(Dictionary<int, int> dictionary, int key)
    {
        dictionary.TryGetValue(key, out int current);
        dictionary[key] = current + 1;
    }
}
