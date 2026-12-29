using SmartWarehouse.Models;

namespace SmartWarehouse.Utilities;

/// <summary>
/// Menu testuale guidato per presentare il progetto, illustrare ogni parametro
/// e raccogliere una configurazione validata con valori predefiniti.
/// </summary>
public static class ConsoleMenu
{
    /// <summary>
    /// Mostra la presentazione iniziale, il riepilogo dei parametri con spiegazione
    /// e restituisce una <see cref="SimulationConfig"/> valida.
    /// </summary>
    public static SimulationConfig PromptForConfig()
    {
        SimulationConfig defaults = SimulationConfig.Default;

        PrintBanner();
        PrintProjectOverview();
        PrintDefaultConfigTable(defaults);

        WriteLineColored("  Scegli una modalità:", ConsoleColor.Cyan);
        Console.WriteLine("    [1] Avvia subito con i valori predefiniti (Invio)");
        Console.WriteLine("    [2] Configura ogni parametro manualmente");
        WriteLineColored("    Suggerimento: durante l'esecuzione premi Ctrl+C per fermare gli ingressi", ConsoleColor.DarkGray);
        WriteLineColored("    e lasciare che gli operatori svuotino tutti i pacchi già in coda.", ConsoleColor.DarkGray);
        Console.WriteLine();

        while (true)
        {
            Console.Write("  Scelta [1]: ");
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

            WriteLineColored("  Scelta non valida. Inserisci 1 oppure 2.", ConsoleColor.Red);
        }
    }

    private static void PrintBanner()
    {
        Console.WriteLine();
        WriteLineColored("╔══════════════════════════════════════════════════════════════════════════════╗", ConsoleColor.Cyan);
        WriteLineColored("║                       SMART WAREHOUSE  -  SIMULATORE                         ║", ConsoleColor.Cyan);
        WriteLineColored("║                 Centro logistico concorrente in C# e .NET 10                 ║", ConsoleColor.DarkCyan);
        WriteLineColored("╚══════════════════════════════════════════════════════════════════════════════╝", ConsoleColor.Cyan);
        Console.WriteLine();
    }

    private static void PrintProjectOverview()
    {
        WriteLineColored("  COME FUNZIONA", ConsoleColor.Yellow);
        Console.WriteLine("  Simuliamo un magazzino reale usando il pattern Produttore-Consumatore:");
        Console.WriteLine("  più ingressi generano pacchi in parallelo, li depositano in un buffer");
        Console.WriteLine("  limitato e più operatori li prelevano per smistarli su postazioni contese.");
        Console.WriteLine();
        WriteLineColored("  [Ingressi] ──► [Buffer (Wait)] ──► [Operatori] ──► [Postazioni K] ──► [Report]", ConsoleColor.Green);
        Console.WriteLine();
        WriteLineColored("  • Channel<T> (Wait):   coda thread-safe; se è piena, i produttori rallentano.", ConsoleColor.DarkGray);
        WriteLineColored("  • SemaphoreSlim:       limita a K i pacchi lavorati nello stesso istante.", ConsoleColor.DarkGray);
        WriteLineColored("  • Interlocked + Lock:  garantiscono ID univoci e contatori sempre coerenti.", ConsoleColor.DarkGray);
        WriteLineColored("  • Graceful shutdown:   al limite o Ctrl+C, stop ingressi e svuotamento coda.", ConsoleColor.DarkGray);
        Console.WriteLine();
    }

    private static void PrintDefaultConfigTable(SimulationConfig defaults)
    {
        WriteLineColored("  PARAMETRI PREDEFINITI", ConsoleColor.Yellow);
        WriteLineColored("  ──────────────────────────────────────────────────────────────────────────────", ConsoleColor.DarkGray);

        PrintConfigRow("Ingressi (produttori)", defaults.EntranceCount.ToString(),
            "Task paralleli che generano pacchi con ID univoco");
        PrintConfigRow("Operatori (consumatori)", defaults.OperatorCount.ToString(),
            "Task che prelevano pacchi e li portano alle postazioni");
        PrintConfigRow("Capacità buffer (Wait)", defaults.BufferCapacity.ToString(),
            "Max pacchi in coda; se piena gli ingressi attendono");
        PrintConfigRow("Capacità postazioni (K)", defaults.SortingCapacity.ToString(),
            "Max smistamenti simultanei (SemaphoreSlim)");
        PrintConfigRow("Limite pacchi", FormatOptionalLimit(defaults.MaxPackages, "pacchi"),
            "Ferma la produzione dopo N pacchi (0 = nessun limite)");
        PrintConfigRow("Durata massima", FormatOptionalDuration(defaults.MaxDuration),
            "Ferma la produzione dopo T secondi (0 = nessuna)");
        PrintConfigRow("Ritardo produzione", $"{defaults.MinProduceDelayMs} - {defaults.MaxProduceDelayMs} ms",
            "Attesa casuale tra un pacco e l'altro per ingresso");
        PrintConfigRow("Ritardo smistamento", $"{defaults.MinSortDelayMs} - {defaults.MaxSortDelayMs} ms",
            "Tempo casuale di lavorazione di un singolo pacco");
        PrintConfigRow("Log verbosi", defaults.EnableVerboseLogs ? "Sì" : "No",
            "Mostra in tempo reale ogni pacco accodato e smistato");

        WriteLineColored("  ──────────────────────────────────────────────────────────────────────────────", ConsoleColor.DarkGray);
        Console.WriteLine();
    }

    private static void PrintConfigRow(string label, string value, string description)
    {
        Console.Write($"  {label,-25}");
        WriteColored($"{value,-14}", ConsoleColor.Green);
        WriteLineColored($"│ {description}", ConsoleColor.DarkGray);
    }

    private static SimulationConfig ReadCustomConfig(SimulationConfig defaults)
    {
        WriteLineColored("  CONFIGURAZIONE MANUALE", ConsoleColor.Yellow);
        WriteLineColored("  Premi Invio per mantenere il valore indicato tra parentesi quadre.", ConsoleColor.DarkGray);
        Console.WriteLine();

        int entranceCount = ReadInt(
            "Numero ingressi (produttori)",
            "Quanti task generano pacchi in parallelo.",
            defaults.EntranceCount, min: 1);

        int operatorCount = ReadInt(
            "Numero operatori (consumatori)",
            "Quanti task prelevano pacchi dal buffer per smistarli.",
            defaults.OperatorCount, min: 1);

        int bufferCapacity = ReadInt(
            "Capacità buffer limitato (Wait)",
            "Max pacchi in attesa in coda; oltre questo limite si attiva la backpressure.",
            defaults.BufferCapacity, min: 1);

        int sortingCapacity = ReadInt(
            "Capacità totale pool postazioni (K)",
            "Max pacchi lavorati contemporaneamente tramite SemaphoreSlim.",
            defaults.SortingCapacity, min: 1);

        int? maxPackages;
        TimeSpan? maxDuration;

        while (true)
        {
            maxPackages = ReadOptionalPositiveInt(
                "Limite massimo pacchi (0 = nessun limite)",
                "La generazione si ferma al raggiungimento di questo numero totale.",
                defaults.MaxPackages);

            int? maxDurationSeconds = ReadOptionalPositiveInt(
                "Durata massima produzione in secondi (0 = nessun limite)",
                "La generazione si ferma allo scadere del tempo (il primo limite che scatta vince).",
                defaults.MaxDuration.HasValue ? (int)Math.Ceiling(defaults.MaxDuration.Value.TotalSeconds) : null);

            maxDuration = maxDurationSeconds.HasValue
                ? TimeSpan.FromSeconds(maxDurationSeconds.Value)
                : null;

            if (maxPackages.HasValue || maxDuration.HasValue)
            {
                break;
            }

            WriteLineColored("  Attenzione: senza limite pacchi né durata massima la simulazione terminerà solo con Ctrl+C.", ConsoleColor.Yellow);
            if (ReadYesNo("Vuoi proseguire comunque? (s/n)", defaultValue: false))
            {
                break;
            }
        }

        int minProduceDelayMs = ReadInt(
            "Ritardo minimo produzione (ms)",
            "Intervallo minimo di attesa tra la creazione di due pacchi dello stesso ingresso.",
            defaults.MinProduceDelayMs, min: 0);

        int maxProduceDelayMs = ReadInt(
            "Ritardo massimo produzione (ms)",
            "Intervallo massimo di attesa tra la creazione di due pacchi (deve essere >= del minimo).",
            Math.Max(defaults.MaxProduceDelayMs, minProduceDelayMs),
            min: minProduceDelayMs);

        int minSortDelayMs = ReadInt(
            "Ritardo minimo smistamento (ms)",
            "Durata minima simulata per smistare un singolo pacco in una postazione.",
            defaults.MinSortDelayMs, min: 0);

        int maxSortDelayMs = ReadInt(
            "Ritardo massimo smistamento (ms)",
            "Durata massima simulata per smistare un pacco (deve essere >= del minimo).",
            Math.Max(defaults.MaxSortDelayMs, minSortDelayMs),
            min: minSortDelayMs);

        WriteLineColored("  • Disattiva i log verbosi per test rapidi ad alto carico o per leggere meglio il report.", ConsoleColor.DarkGray);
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

    private static int ReadInt(string prompt, string hint, int defaultValue, int min)
    {
        WriteLineColored($"  • {hint}", ConsoleColor.DarkGray);

        while (true)
        {
            Console.Write($"  {prompt} [{defaultValue}]: ");
            string? input = Console.ReadLine();

            if (input is null || string.IsNullOrWhiteSpace(input))
            {
                return defaultValue;
            }

            if (int.TryParse(input.Trim(), out int value) && value >= min)
            {
                return value;
            }

            WriteLineColored($"  Valore non valido. Inserisci un numero intero >= {min}.", ConsoleColor.Red);
        }
    }

    private static int? ReadOptionalPositiveInt(string prompt, string hint, int? defaultValue)
    {
        WriteLineColored($"  • {hint}", ConsoleColor.DarkGray);
        string defaultLabel = defaultValue.HasValue ? defaultValue.Value.ToString() : "0";

        while (true)
        {
            Console.Write($"  {prompt} [{defaultLabel}]: ");
            string? input = Console.ReadLine();

            if (input is null || string.IsNullOrWhiteSpace(input))
            {
                return defaultValue;
            }

            if (int.TryParse(input.Trim(), out int value) && value >= 0)
            {
                return value == 0 ? null : value;
            }

            WriteLineColored("  Valore non valido. Inserisci 0 (nessun limite) oppure un intero positivo.", ConsoleColor.Red);
        }
    }

    private static bool ReadYesNo(string prompt, bool defaultValue)
    {
        string defaultLabel = defaultValue ? "s" : "n";

        while (true)
        {
            Console.Write($"  {prompt} [{defaultLabel}]: ");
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

            WriteLineColored("  Risposta non valida. Inserisci 's' oppure 'n'.", ConsoleColor.Red);
        }
    }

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

    private static string FormatOptionalLimit(int? limit, string unit) =>
        limit.HasValue ? $"{limit.Value} {unit}" : "nessuno";

    private static string FormatOptionalDuration(TimeSpan? duration) =>
        duration.HasValue ? $"{duration.Value.TotalSeconds:0.#} s" : "nessuna";
}
