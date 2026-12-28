namespace SmartWarehouse.Models;

/// <summary>
/// Parametri immutabili di configurazione di una simulazione SmartWarehouse.
/// </summary>
public sealed record SimulationConfig(
    int EntranceCount,
    int OperatorCount,
    int BufferCapacity,
    int SortingCapacity,
    int? MaxPackages,
    TimeSpan? MaxDuration,
    int MinProduceDelayMs,
    int MaxProduceDelayMs,
    int MinSortDelayMs,
    int MaxSortDelayMs,
    bool EnableVerboseLogs)
{
    /// <summary>
    /// Configurazione predefinita pronta per test rapidi ed esperimenti didattici.
    /// </summary>
    public static SimulationConfig Default { get; } = new(
        EntranceCount: 3,
        OperatorCount: 4,
        BufferCapacity: 10,
        SortingCapacity: 2,
        MaxPackages: 50,
        MaxDuration: TimeSpan.FromSeconds(30),
        MinProduceDelayMs: 100,
        MaxProduceDelayMs: 350,
        MinSortDelayMs: 200,
        MaxSortDelayMs: 500,
        EnableVerboseLogs: true);

    /// <summary>
    /// Verifica che tutti i parametri rispettino i vincoli minimi di validità.
    /// </summary>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(EntranceCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(OperatorCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(BufferCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(SortingCapacity, 1);

        if (MaxPackages.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(MaxPackages.Value, 1, nameof(MaxPackages));
        }

        if (MaxDuration.HasValue && MaxDuration.Value <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxDuration),
                MaxDuration,
                "La durata massima deve essere maggiore di zero.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(MinProduceDelayMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxProduceDelayMs, MinProduceDelayMs);
        ArgumentOutOfRangeException.ThrowIfNegative(MinSortDelayMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxSortDelayMs, MinSortDelayMs);
    }
}
