using SmartWarehouse.Models;

namespace SmartWarehouse.Utilities;

/// <summary>
/// Menu testuale guidato per configurare i parametri della simulazione
/// con validazione robusta dell'input e valori predefiniti.
/// </summary>
public static class ConsoleMenu
{
    /// <summary>
    /// Mostra il menu iniziale e restituisce una <see cref="SimulationConfig"/> valida.
    /// </summary>
    public static SimulationConfig PromptForConfig()
    {
        SimulationConfig defaults = SimulationConfig.Default;

        Console.WriteLine("============================================================");
        Console.WriteLine("               SMART WAREHOUSE - SIMULATORE");
        Console.WriteLine("============================================================");
        Console.WriteLine("Configurazione predefinita:");
        Console.WriteLine($"  - Ingressi (produttori):       {defaults.EntranceCount}");
        Console.WriteLine($"  - Operatori (consumatori):     {defaults.OperatorCount}");
        Console.WriteLine($"  - Capacità buffer (Wait):      {defaults.BufferCapacity}");
        Console.WriteLine($"  - Capacità postazioni (K):     {defaults.SortingCapacity}");
        Console.WriteLine($"  - Limite pacchi:               {FormatOptionalLimit(defaults.MaxPackages, "pacchi")}");
        Console.WriteLine($"  - Durata massima:              {FormatOptionalDuration(defaults.MaxDuration)}");
        Console.WriteLine($"  - Ritardo produzione (ms):     {defaults.MinProduceDelayMs} - {defaults.MaxProduceDelayMs}");
        Console.WriteLine($"  - Ritardo smistamento (ms):    {defaults.MinSortDelayMs} - {defaults.MaxSortDelayMs}");
        Console.WriteLine($"  - Log verbosi singoli pacchi:  {(defaults.EnableVerboseLogs ? "Sì" : "No")}");
        Console.WriteLine();
        Console.WriteLine("Scegli una modalità:");
        Console.WriteLine("  [1] Avvia con valori predefiniti (Invio)");
        Console.WriteLine("  [2] Configura parametri manualmente");

        while (true)
        {
            Console.Write("Scelta [1]: ");
            string? choice = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(choice) || choice == "1")
            {
                Console.WriteLine();
                return defaults;
            }

            if (choice == "2")
            {
                Console.WriteLine();
                return ReadCustomConfig(defaults);
            }

            Console.WriteLine("Scelta non valida. Inserisci 1 oppure 2.");
        }
    }

    private static SimulationConfig ReadCustomConfig(SimulationConfig defaults)
    {
        int entranceCount = ReadInt("Numero ingressi (produttori)", defaults.EntranceCount, min: 1);
        int operatorCount = ReadInt("Numero operatori (consumatori)", defaults.OperatorCount, min: 1);
        int bufferCapacity = ReadInt("Capacità buffer limitato (modalità Wait)", defaults.BufferCapacity, min: 1);
        int sortingCapacity = ReadInt("Capacità totale pool postazioni (K)", defaults.SortingCapacity, min: 1);

        int? maxPackages;
        TimeSpan? maxDuration;

        while (true)
        {
            maxPackages = ReadOptionalPositiveInt(
                "Limite massimo pacchi (0 = nessun limite)",
                defaults.MaxPackages);

            int? maxDurationSeconds = ReadOptionalPositiveInt(
                "Durata massima produzione in secondi (0 = nessun limite)",
                defaults.MaxDuration.HasValue ? (int)Math.Ceiling(defaults.MaxDuration.Value.TotalSeconds) : null);

            maxDuration = maxDurationSeconds.HasValue
                ? TimeSpan.FromSeconds(maxDurationSeconds.Value)
                : null;

            if (maxPackages.HasValue || maxDuration.HasValue)
            {
                break;
            }

            Console.WriteLine("Attenzione: senza limite pacchi né durata massima la simulazione terminerà solo con Ctrl+C.");
            if (ReadYesNo("Vuoi proseguire comunque? (s/n)", defaultValue: false))
            {
                break;
            }
        }

        int minProduceDelayMs = ReadInt("Ritardo minimo produzione (ms)", defaults.MinProduceDelayMs, min: 0);
        int maxProduceDelayMs = ReadInt(
            "Ritardo massimo produzione (ms)",
            Math.Max(defaults.MaxProduceDelayMs, minProduceDelayMs),
            min: minProduceDelayMs);

        int minSortDelayMs = ReadInt("Ritardo minimo smistamento (ms)", defaults.MinSortDelayMs, min: 0);
        int maxSortDelayMs = ReadInt(
            "Ritardo massimo smistamento (ms)",
            Math.Max(defaults.MaxSortDelayMs, minSortDelayMs),
            min: minSortDelayMs);

        bool enableVerboseLogs = ReadYesNo("Abilitare log dettagliati per ogni pacco? (s/n)", defaults.EnableVerboseLogs);

        SimulationConfig config = new(
            EntranceCount: entranceCount,
            OperatorCount: operatorCount,
            BufferCapacity: bufferCapacity,
            SortingCapacity: sortingCapacity,
            MaxPackages: maxPackages,
            MaxDuration: maxDuration,
            MinProduceDelayMs: minProduceDelayMs,
            MaxProduceDelayMs: maxProduceDelayMs,
            MinSortDelayMs: minSortDelayMs,
            MaxSortDelayMs: maxSortDelayMs,
            EnableVerboseLogs: enableVerboseLogs);

        config.Validate();
        Console.WriteLine();
        return config;
    }

    private static int ReadInt(string prompt, int defaultValue, int min)
    {
        while (true)
        {
            Console.Write($"{prompt} [{defaultValue}]: ");
            string? input = Console.ReadLine();

            if (input is null || string.IsNullOrWhiteSpace(input))
            {
                return defaultValue;
            }

            if (int.TryParse(input.Trim(), out int value) && value >= min)
            {
                return value;
            }

            Console.WriteLine($"Valore non valido. Inserisci un numero intero >= {min}.");
        }
    }

    private static int? ReadOptionalPositiveInt(string prompt, int? defaultValue)
    {
        string defaultLabel = defaultValue.HasValue ? defaultValue.Value.ToString() : "0";

        while (true)
        {
            Console.Write($"{prompt} [{defaultLabel}]: ");
            string? input = Console.ReadLine();

            if (input is null || string.IsNullOrWhiteSpace(input))
            {
                return defaultValue;
            }

            if (int.TryParse(input.Trim(), out int value) && value >= 0)
            {
                return value == 0 ? null : value;
            }

            Console.WriteLine("Valore non valido. Inserisci 0 (nessun limite) oppure un intero positivo.");
        }
    }

    private static bool ReadYesNo(string prompt, bool defaultValue)
    {
        string defaultLabel = defaultValue ? "s" : "n";

        while (true)
        {
            Console.Write($"{prompt} [{defaultLabel}]: ");
            string? input = Console.ReadLine();

            if (input is null || string.IsNullOrWhiteSpace(input))
            {
                return defaultValue;
            }

            string normalized = input.Trim().ToLowerInvariant();
            if (normalized is "s" or "si" or "sì" or "y" or "yes")
            {
                return true;
            }

            if (normalized is "n" or "no")
            {
                return false;
            }

            Console.WriteLine("Risposta non valida. Inserisci 's' oppure 'n'.");
        }
    }

    private static string FormatOptionalLimit(int? limit, string unit) =>
        limit.HasValue ? $"{limit.Value} {unit}" : "nessuno";

    private static string FormatOptionalDuration(TimeSpan? duration) =>
        duration.HasValue ? $"{duration.Value.TotalSeconds:0.#} s" : "nessuna";
}
