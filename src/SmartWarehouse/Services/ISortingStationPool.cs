namespace SmartWarehouse.Services;

/// <summary>
/// Tempi misurati per una singola esecuzione su uno slot del pool di postazioni.
/// </summary>
/// <param name="WaitDuration">Tempo trascorso in attesa di uno slot libero.</param>
/// <param name="ServiceDuration">Tempo effettivo di esecuzione dell'azione di smistamento.</param>
public readonly record struct SortingSlotResult(TimeSpan WaitDuration, TimeSpan ServiceDuration);

/// <summary>
/// Contratto del pool unico di postazioni di smistamento a capacità limitata.
/// </summary>
public interface ISortingStationPool
{
    /// <summary>Capacità totale massima (K) del pool di postazioni.</summary>
    int MaxCapacity { get; }

    /// <summary>Numero di slot attualmente disponibili.</summary>
    int AvailableSlots { get; }

    /// <summary>
    /// Attende uno slot libero, esegue l'azione di smistamento e garantisce sempre il rilascio dello slot.
    /// Non accetta il token dei produttori per assicurare il completo svuotamento del buffer (draining).
    /// </summary>
    Task<SortingSlotResult> ExecuteWithSlotAsync(Func<Task> sortAction);
}
