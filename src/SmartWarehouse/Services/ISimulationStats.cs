using SmartWarehouse.Models;

namespace SmartWarehouse.Services;

/// <summary>
/// Contratto per la prenotazione atomica degli ID e la raccolta thread-safe delle statistiche.
/// </summary>
public interface ISimulationStats
{
    /// <summary>
    /// Prenota in modo atomico il prossimo ID pacco nel rispetto dell'eventuale limite massimo.
    /// Restituisce <see langword="false"/> se il limite è già stato raggiunto.
    /// </summary>
    bool TryReservePackageId(int? maxPackages, out int packageId);

    /// <summary>Registra l'avvenuto inserimento di un pacco nel buffer.</summary>
    void RecordEnqueued();

    /// <summary>Registra un pacco prenotato ma annullato prima dell'inserimento nel buffer.</summary>
    void RecordCancelledBeforeEnqueue();

    /// <summary>Registra un evento di attesa dovuto al buffer pieno (backpressure).</summary>
    void RecordBackpressure(TimeSpan waitDuration);

    /// <summary>Registra il completamento dello smistamento di un pacco con relative metriche.</summary>
    void RecordSorted(
        int entranceId,
        int operatorId,
        TimeSpan queueWait,
        TimeSpan stationWait,
        TimeSpan sortDuration);

    /// <summary>Registra un errore imprevisto avvenuto durante lo smistamento di un pacco.</summary>
    void RecordFailed(int entranceId, int operatorId);

    /// <summary>Costruisce uno snapshot immutabile e coerente delle statistiche finali.</summary>
    SimulationReport BuildReport(ShutdownReason reason, TimeSpan elapsed);
}
