namespace SmartWarehouse.Models;

/// <summary>
/// Rappresenta un singolo pacco che transita nel magazzino.
/// I timestamp usano valori monotonici di <see cref="System.Diagnostics.Stopwatch"/>
/// per misurare le latenze senza risentire di eventuali salti dell'orologio di sistema.
/// </summary>
/// <param name="Id">Identificativo univoco e sequenziale del pacco.</param>
/// <param name="EntranceId">Identificativo dell'ingresso (produttore) che ha generato il pacco.</param>
/// <param name="CreatedTimestamp">Timestamp monotonico di creazione del pacco.</param>
/// <param name="EnqueuedTimestamp">Timestamp monotonico di effettivo ingresso nel buffer.</param>
public sealed record Package(
    int Id,
    int EntranceId,
    long CreatedTimestamp,
    long EnqueuedTimestamp = 0);
