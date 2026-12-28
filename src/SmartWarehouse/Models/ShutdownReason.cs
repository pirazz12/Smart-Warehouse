namespace SmartWarehouse.Models;

/// <summary>
/// Indica la prima causa che ha determinato l'arresto della generazione di nuovi pacchi.
/// </summary>
public enum ShutdownReason
{
    /// <summary>Raggiunto il numero totale massimo di pacchi configurato.</summary>
    PackageLimitReached,

    /// <summary>Scaduta la durata massima di produzione configurata.</summary>
    DurationLimitReached,

    /// <summary>Interruzione richiesta dall'utente (Ctrl+C) con graceful shutdown.</summary>
    UserCancelled
}
