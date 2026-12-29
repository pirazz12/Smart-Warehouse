using SmartWarehouse.Models;

namespace SmartWarehouse.Utilities;

/// <summary>
/// Formatta e stampa a console il report finale di una simulazione SmartWarehouse,
/// affiancando una breve spiegazione a ogni metrica e mostrando il bilanciamento grafico.
/// </summary>
public static class ReportPrinter
{
    private const int BarWidth = 18;

    /// <summary>
    /// Stampa statistiche, tempi, distribuzioni e verifica esplicita dell'invariante dei contatori.
    /// </summary>
    public static void Print(SimulationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        Console.WriteLine();
        WriteLineColored("╔══════════════════════════════════════════════════════════════════════════════╗", ConsoleColor.Cyan);
        WriteLineColored("║                       REPORT FINALE DELLA SIMULAZIONE                        ║", ConsoleColor.Cyan);
        WriteLineColored("╚══════════════════════════════════════════════════════════════════════════════╝", ConsoleColor.Cyan);
        Console.WriteLine();

        PrintSectionTitle("RIEPILOGO GENERALE");
        PrintMetricRow("Motivo arresto", FormatShutdownReason(report.ShutdownReason),
            "Prima condizione che ha fermato i produttori", ConsoleColor.Yellow);
        PrintMetricRow("Durata totale", $"{report.ElapsedDuration.TotalSeconds:F2} s",
            "Tempo dall'avvio allo svuotamento completo", ConsoleColor.Green);
        PrintMetricRow("Throughput", $"{report.ThroughputPackagesPerSecond:F2} p/s",
            "Velocità media effettiva di smistamento", ConsoleColor.Green);

        Console.WriteLine();
        PrintSectionTitle("CONTATORI PACCHI");
        PrintMetricRow("Generati", report.TotalGenerated.ToString(),
            "ID univoci prenotati dagli ingressi");
        PrintMetricRow("Accodati", report.TotalEnqueued.ToString(),
            "Pacchi effettivamente entrati nel buffer");
        PrintMetricRow("Smistati", report.TotalSorted.ToString(),
            "Pacchi lavorati con successo dagli operatori", ConsoleColor.Green);
        PrintMetricRow("Annullati pre-coda", report.TotalCancelledBeforeEnqueue.ToString(),
            "Prenotati ma fermati prima dell'accodamento",
            report.TotalCancelledBeforeEnqueue > 0 ? ConsoleColor.Yellow : ConsoleColor.White);
        PrintMetricRow("Falliti", report.TotalFailed.ToString(),
            "Errori imprevisti durante lo smistamento",
            report.TotalFailed > 0 ? ConsoleColor.Red : ConsoleColor.White);

        Console.WriteLine();
        PrintSectionTitle("VERIFICA DELLE INVARIANTI");
        int accountedTotal = report.TotalSorted + report.TotalCancelledBeforeEnqueue + report.TotalFailed;
        PrintCheck(
            $"Generati ({report.TotalGenerated}) == Smistati ({report.TotalSorted}) + Annullati ({report.TotalCancelledBeforeEnqueue}) + Falliti ({report.TotalFailed}) [{accountedTotal}]",
            "Nessun pacco creato è andato perso o contato due volte.",
            report.IsInvariantValid);

        int queueAccounted = report.TotalSorted + report.TotalFailed;
        PrintCheck(
            $"Accodati ({report.TotalEnqueued}) == Smistati ({report.TotalSorted}) + Falliti ({report.TotalFailed}) [{queueAccounted}]",
            "Ogni pacco entrato nel buffer è stato svuotato prima della chiusura.",
            report.IsQueueInvariantValid);

        Console.WriteLine();
        PrintSectionTitle("BACKPRESSURE (BUFFER PIENO, MODALITÀ WAIT)");
        PrintMetricRow("Eventi di attesa", report.BackpressureEvents.ToString(),
            "Volte in cui un ingresso ha trovato la coda piena",
            report.BackpressureEvents > 0 ? ConsoleColor.Yellow : ConsoleColor.Green);
        PrintMetricRow("Attesa totale", $"{report.TotalBackpressureWaitMs:F2} ms",
            "Somma delle attese dei produttori su coda piena");
        PrintMetricRow("Attesa massima", $"{report.MaxBackpressureWaitMs:F2} ms",
            "Singolo blocco più lungo dovuto al buffer pieno");

        Console.WriteLine();
        PrintSectionTitle("LATENZE E TEMPI DI SERVIZIO");
        PrintMetricRow("Attesa coda (media)", $"{report.AvgQueueWaitMs:F2} ms",
            "Tempo medio trascorso dal pacco nel buffer");
        PrintMetricRow("Attesa coda (max)", $"{report.MaxQueueWaitMs:F2} ms",
            "Attesa più lunga di un pacco prima del prelievo");
        PrintMetricRow("Attesa postaz. (med)", $"{report.AvgStationWaitMs:F2} ms",
            "Tempo medio in attesa di uno slot SemaphoreSlim");
        PrintMetricRow("Attesa postaz. (max)", $"{report.MaxStationWaitMs:F2} ms",
            "Attesa più lunga per una postazione libera");
        PrintMetricRow("Smistamento (medio)", $"{report.AvgSortDurationMs:F2} ms",
            "Durata media della lavorazione nello slot");

        PrintDistribution("PACCHI SMISTATI PER INGRESSO", "Ingresso", report.PackagesByEntrance, report.TotalSorted);
        PrintDistribution("PACCHI SMISTATI PER OPERATORE", "Operatore", report.PackagesByOperator, report.TotalSorted);

        Console.WriteLine();
        WriteLineColored("════════════════════════════════════════════════════════════════════════════════", ConsoleColor.Cyan);
        Console.WriteLine();
    }

    private static void PrintSectionTitle(string title)
    {
        WriteLineColored($"  {title}", ConsoleColor.Yellow);
        WriteLineColored("  ──────────────────────────────────────────────────────────────────────────────", ConsoleColor.DarkGray);
    }

    private static void PrintMetricRow(
        string label,
        string value,
        string explanation,
        ConsoleColor valueColor = ConsoleColor.White)
    {
        Console.Write($"  {label,-22}");
        WriteColored($"{value,-16}", valueColor);
        WriteLineColored($"│ {explanation}", ConsoleColor.DarkGray);
    }

    private static void PrintDistribution(
        string title,
        string label,
        IReadOnlyDictionary<int, int> distribution,
        int totalSorted)
    {
        Console.WriteLine();
        PrintSectionTitle(title);

        if (distribution.Count == 0 || totalSorted == 0)
        {
            WriteLineColored("  (nessun pacco smistato)", ConsoleColor.DarkGray);
            return;
        }

        int maxValue = distribution.Values.Max();

        foreach (KeyValuePair<int, int> entry in distribution.OrderBy(kv => kv.Key))
        {
            double percentage = entry.Value * 100.0 / totalSorted;
            int filled = maxValue > 0 ? (int)Math.Round(entry.Value * (double)BarWidth / maxValue) : 0;
            string bar = new string('█', filled) + new string('░', BarWidth - filled);

            string itemLabel = $"{label} {entry.Key}";
            Console.Write($"  {itemLabel,-13} ");
            WriteColored(bar, ConsoleColor.Cyan);
            Console.Write($"  {entry.Value,4} pacchi ");
            WriteLineColored($"({percentage,5:F1}%)", ConsoleColor.DarkGray);
        }
    }

    private static void PrintCheck(string expression, string explanation, bool isValid)
    {
        string status = isValid ? "OK" : "ERRORE";
        ConsoleColor statusColor = isValid ? ConsoleColor.Green : ConsoleColor.Red;

        Console.Write("  [");
        WriteColored(status, statusColor);
        Console.WriteLine($"] {expression}");
        WriteLineColored($"       └─ {explanation}", ConsoleColor.DarkGray);
    }

    private static string FormatShutdownReason(ShutdownReason reason) => reason switch
    {
        ShutdownReason.PackageLimitReached => "Limite pacchi",
        ShutdownReason.DurationLimitReached => "Durata scaduta",
        ShutdownReason.UserCancelled => "Ctrl+C (drain)",
        _ => reason.ToString()
    };

    private static void WriteColored(string text, ConsoleColor color)
    {
        ConsoleColor previous = Console.ForegroundColor;
        try
        {
            Console.ForegroundColor = color;
            Console.Write(text);
        }
        finally
        {
            Console.ForegroundColor = previous;
        }
    }

    private static void WriteLineColored(string text, ConsoleColor color)
    {
        WriteColored(text, color);
        Console.WriteLine();
    }
}
