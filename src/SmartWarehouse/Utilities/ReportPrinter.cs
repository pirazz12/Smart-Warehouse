using SmartWarehouse.Models;

namespace SmartWarehouse.Utilities;

/// <summary>
/// Formatta e stampa a console il report finale di una simulazione SmartWarehouse.
/// </summary>
public static class ReportPrinter
{
    /// <summary>
    /// Stampa statistiche, tempi, distribuzioni e verifica esplicita dell'invariante dei contatori.
    /// </summary>
    public static void Print(SimulationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        Console.WriteLine();
        Console.WriteLine("============================================================");
        Console.WriteLine("                  REPORT FINALE SIMULAZIONE");
        Console.WriteLine("============================================================");
        Console.WriteLine($"Motivo arresto produzione:     {FormatShutdownReason(report.ShutdownReason)}");
        Console.WriteLine($"Durata totale esecuzione:      {report.ElapsedDuration.TotalSeconds:F2} s");
        Console.WriteLine($"Throughput effettivo:          {report.ThroughputPackagesPerSecond:F2} pacchi/s");

        Console.WriteLine();
        Console.WriteLine("--- Contatori pacchi ---");
        Console.WriteLine($"Generati (ID prenotati):       {report.TotalGenerated}");
        Console.WriteLine($"Accodati nel buffer:           {report.TotalEnqueued}");
        Console.WriteLine($"Smistati con successo:         {report.TotalSorted}");
        Console.WriteLine($"Annullati prima dell'accod.:   {report.TotalCancelledBeforeEnqueue}");
        Console.WriteLine($"Falliti in lavorazione:        {report.TotalFailed}");

        Console.WriteLine();
        Console.WriteLine("--- Verifica invariante ---");
        int accountedTotal = report.TotalSorted + report.TotalCancelledBeforeEnqueue + report.TotalFailed;
        PrintCheck(
            $"Generati ({report.TotalGenerated}) == Smistati ({report.TotalSorted}) + Annullati ({report.TotalCancelledBeforeEnqueue}) + Falliti ({report.TotalFailed}) [{accountedTotal}]",
            report.IsInvariantValid);

        int queueAccounted = report.TotalSorted + report.TotalFailed;
        PrintCheck(
            $"Accodati ({report.TotalEnqueued}) == Smistati ({report.TotalSorted}) + Falliti ({report.TotalFailed}) [{queueAccounted}]",
            report.IsQueueInvariantValid);

        Console.WriteLine();
        Console.WriteLine("--- Backpressure (buffer pieno, modalità Wait) ---");
        Console.WriteLine($"Eventi di attesa produttori:   {report.BackpressureEvents}");
        Console.WriteLine($"Attesa totale backpressure:    {report.TotalBackpressureWaitMs:F2} ms");
        Console.WriteLine($"Attesa massima backpressure:   {report.MaxBackpressureWaitMs:F2} ms");

        Console.WriteLine();
        Console.WriteLine("--- Latenze e tempi di servizio ---");
        Console.WriteLine($"Attesa in coda (media / max):  {report.AvgQueueWaitMs:F2} ms / {report.MaxQueueWaitMs:F2} ms");
        Console.WriteLine($"Attesa postazione (media/max): {report.AvgStationWaitMs:F2} ms / {report.MaxStationWaitMs:F2} ms");
        Console.WriteLine($"Durata smistamento media:      {report.AvgSortDurationMs:F2} ms");

        PrintDistribution("Pacchi smistati per ingresso", "Ingresso", report.PackagesByEntrance);
        PrintDistribution("Pacchi smistati per operatore", "Operatore", report.PackagesByOperator);

        Console.WriteLine("============================================================");
    }

    private static void PrintDistribution(
        string title,
        string label,
        IReadOnlyDictionary<int, int> distribution)
    {
        Console.WriteLine();
        Console.WriteLine($"--- {title} ---");

        if (distribution.Count == 0)
        {
            Console.WriteLine("  (nessun pacco smistato)");
            return;
        }

        foreach (KeyValuePair<int, int> entry in distribution.OrderBy(kv => kv.Key))
        {
            Console.WriteLine($"  {label} {entry.Key}: {entry.Value}");
        }
    }

    private static void PrintCheck(string description, bool isValid)
    {
        string status = isValid ? "OK" : "ERRORE";
        ConsoleColor statusColor = isValid ? ConsoleColor.Green : ConsoleColor.Red;

        Console.Write("  [");
        ConsoleColor previousColor = Console.ForegroundColor;
        try
        {
            Console.ForegroundColor = statusColor;
            Console.Write(status);
        }
        finally
        {
            Console.ForegroundColor = previousColor;
        }

        Console.WriteLine($"] {description}");
    }

    private static string FormatShutdownReason(ShutdownReason reason) => reason switch
    {
        ShutdownReason.PackageLimitReached => "Limite massimo pacchi raggiunto",
        ShutdownReason.DurationLimitReached => "Durata massima di produzione scaduta",
        ShutdownReason.UserCancelled => "Interruzione utente (Ctrl+C) - graceful shutdown",
        _ => reason.ToString()
    };
}
