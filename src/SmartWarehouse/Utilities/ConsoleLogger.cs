using System.Diagnostics;

namespace SmartWarehouse.Utilities;

/// <summary>
/// Logger thread-safe su console con timestamp relativo dall'avvio della simulazione.
/// Utilizza <see cref="Lock"/> (.NET 9/10) per serializzare la stampa ed evitare
/// righe mescolate o colori sovrascritti da task concorrenti.
/// </summary>
public sealed class ConsoleLogger
{
    private readonly Lock _consoleLock = new();
    private readonly bool _enableVerboseLogs;
    private long _startTimestamp;

    public ConsoleLogger(bool enableVerboseLogs = true)
    {
        _enableVerboseLogs = enableVerboseLogs;
        _startTimestamp = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Reimposta il riferimento temporale iniziale usato nei prefissi di log.
    /// </summary>
    public void ResetClock()
    {
        // Scrittura atomica del timestamp iniziale senza acquisire il lock di console.
        Interlocked.Exchange(ref _startTimestamp, Stopwatch.GetTimestamp());
    }

    public void LogInfo(string message) => WriteLine("INFO", message, ConsoleColor.Cyan);

    public void LogEvent(string message)
    {
        if (!_enableVerboseLogs)
        {
            return;
        }

        WriteLine("EVNT", message, ConsoleColor.Gray);
    }

    public void LogWarning(string message) => WriteLine("WARN", message, ConsoleColor.Yellow);

    public void LogError(string message) => WriteLine("ERR ", message, ConsoleColor.Red);

    private void WriteLine(string level, string message, ConsoleColor levelColor)
    {
        long start = Interlocked.Read(ref _startTimestamp);
        TimeSpan elapsed = Stopwatch.GetElapsedTime(start);
        string timestamp = $"  [{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}.{elapsed.Milliseconds:000}]";

        // Sezione critica breve e sincrona (nessun await, nessun lock annidato):
        // impedisce race condition sull'output e sui colori della console.
        lock (_consoleLock)
        {
            ConsoleColor previousColor = Console.ForegroundColor;
            try
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write($"{timestamp} │ ");

                Console.ForegroundColor = levelColor;
                Console.Write(level);

                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(" │ ");
            }
            finally
            {
                Console.ForegroundColor = previousColor;
            }

            Console.WriteLine(message);
        }
    }
}
