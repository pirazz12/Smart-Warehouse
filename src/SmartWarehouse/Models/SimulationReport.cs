namespace SmartWarehouse.Models;

/// <summary>
/// Snapshot immutabile delle statistiche finali di una simulazione SmartWarehouse.
/// </summary>
public sealed record SimulationReport
{
    /// <summary>Motivo che ha fermato la generazione dei pacchi.</summary>
    public required ShutdownReason ShutdownReason { get; init; }

    /// <summary>Durata complessiva della simulazione (incluso lo svuotamento finale della coda).</summary>
    public required TimeSpan ElapsedDuration { get; init; }

    /// <summary>Totale pacchi prenotati con ID univoco dai produttori.</summary>
    public required int TotalGenerated { get; init; }

    /// <summary>Totale pacchi inseriti con successo nel buffer limitato.</summary>
    public required int TotalEnqueued { get; init; }

    /// <summary>Totale pacchi smistati con successo dagli operatori.</summary>
    public required int TotalSorted { get; init; }

    /// <summary>Totale pacchi prenotati ma annullati prima dell'inserimento nel buffer.</summary>
    public required int TotalCancelledBeforeEnqueue { get; init; }

    /// <summary>Totale pacchi falliti per errore imprevisto durante lo smistamento.</summary>
    public required int TotalFailed { get; init; }

    /// <summary>Numero di volte in cui un produttore ha dovuto attendere per buffer pieno.</summary>
    public required int BackpressureEvents { get; init; }

    /// <summary>Tempo cumulativo di attesa dovuto alla backpressure (millisecondi).</summary>
    public required double TotalBackpressureWaitMs { get; init; }

    /// <summary>Attesa massima registrata su un singolo evento di backpressure (millisecondi).</summary>
    public required double MaxBackpressureWaitMs { get; init; }

    /// <summary>Attesa media dei pacchi nel buffer prima del prelievo (millisecondi).</summary>
    public required double AvgQueueWaitMs { get; init; }

    /// <summary>Attesa massima registrata nel buffer (millisecondi).</summary>
    public required double MaxQueueWaitMs { get; init; }

    /// <summary>Attesa media per acquisire uno slot nel pool di postazioni (millisecondi).</summary>
    public required double AvgStationWaitMs { get; init; }

    /// <summary>Attesa massima per acquisire uno slot nel pool di postazioni (millisecondi).</summary>
    public required double MaxStationWaitMs { get; init; }

    /// <summary>Durata media dell'operazione di smistamento (millisecondi).</summary>
    public required double AvgSortDurationMs { get; init; }

    /// <summary>Velocità effettiva di smistamento (pacchi al secondo).</summary>
    public required double ThroughputPackagesPerSecond { get; init; }

    /// <summary>Numero di pacchi smistati raggruppati per ingresso di origine.</summary>
    public required IReadOnlyDictionary<int, int> PackagesByEntrance { get; init; }

    /// <summary>Numero di pacchi smistati raggruppati per operatore.</summary>
    public required IReadOnlyDictionary<int, int> PackagesByOperator { get; init; }

    /// <summary>
    /// Verifica l'invariante generale: ogni pacco generato è stato smistato,
    /// annullato prima dell'accodamento oppure segnato come fallito.
    /// </summary>
    public bool IsInvariantValid =>
        TotalGenerated == TotalSorted + TotalCancelledBeforeEnqueue + TotalFailed;

    /// <summary>
    /// Verifica l'invariante di coda: nessun pacco accodato nel buffer è andato perso.
    /// </summary>
    public bool IsQueueInvariantValid =>
        TotalEnqueued == TotalSorted + TotalFailed;
}
