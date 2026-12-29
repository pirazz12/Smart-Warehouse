using System.Diagnostics;

namespace SmartWarehouse.Services;

/// <summary>
/// Implementazione del pool unico di postazioni di smistamento con capacità totale K,
/// sincronizzato tramite <see cref="SemaphoreSlim"/>.
/// </summary>
public sealed class SortingStationPool : ISortingStationPool, IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private int _disposed;

    public SortingStationPool(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        MaxCapacity = capacity;
        _semaphore = new SemaphoreSlim(initialCount: capacity, maxCount: capacity);
    }

    public int MaxCapacity { get; }

    public int AvailableSlots => _semaphore.CurrentCount;

    public async Task<SortingSlotResult> ExecuteWithSlotAsync(Func<Task> sortAction)
    {
        ArgumentNullException.ThrowIfNull(sortAction);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        // Attesa asincrona senza CancellationToken dei produttori:
        // garantisce che ogni pacco già prelevato dal buffer venga sempre smistato fino al termine.
        long waitStart = Stopwatch.GetTimestamp();
        await _semaphore.WaitAsync().ConfigureAwait(false);
        TimeSpan waitDuration = Stopwatch.GetElapsedTime(waitStart);

        long serviceStart = Stopwatch.GetTimestamp();
        try
        {
            await sortAction().ConfigureAwait(false);
        }
        finally
        {
            // Il rilascio nel blocco finally previene deadlock da slot mai liberati
            // anche in caso di eccezione durante lo smistamento.
            _semaphore.Release();
        }

        TimeSpan serviceDuration = Stopwatch.GetElapsedTime(serviceStart);
        return new SortingSlotResult(waitDuration, serviceDuration);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _semaphore.Dispose();
        }
    }
}
