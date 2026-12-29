using System.Text;
using SmartWarehouse.Models;
using SmartWarehouse.Services;
using SmartWarehouse.Utilities;

namespace SmartWarehouse;

/// <summary>
/// Entry point e composition root dell'applicazione SmartWarehouse.
/// </summary>
public static class Program
{
    public static async Task Main()
    {
        // Abilita UTF-8 per visualizzare correttamente bordi e caratteri accentati su Windows.
        Console.OutputEncoding = Encoding.UTF8;

        SimulationConfig config = ConsoleMenu.PromptForConfig();
        ConsoleLogger logger = new(config.EnableVerboseLogs);

        using CancellationTokenSource externalStopCts = new();
        int cancelRequested = 0;

        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            // Impedisce la chiusura forzata del processo così da consentire il graceful shutdown.
            e.Cancel = true;

            if (Interlocked.Exchange(ref cancelRequested, 1) == 0)
            {
                logger.LogWarning("Ctrl+C rilevato: avvio graceful shutdown (stop ingressi e svuotamento coda)...");
                externalStopCts.Cancel();
            }
            else
            {
                logger.LogWarning("Shutdown già in corso: attendo lo svuotamento dei pacchi già accodati...");
            }
        };

        Console.CancelKeyPress += cancelHandler;
        try
        {
            WarehouseCoordinator coordinator = new(config, logger);
            SimulationReport report = await coordinator.RunAsync(externalStopCts.Token);
            ReportPrinter.Print(report);
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }
}
