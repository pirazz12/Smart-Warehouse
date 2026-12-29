using System.Diagnostics;
using System.Threading.Channels;
using SmartWarehouse.Models;

namespace SmartWarehouse.Services;

/// <summary>
/// Buffer condiviso a capacità limitata basato su <see cref="Channel{T}"/>
/// configurato in modalità <see cref="BoundedChannelFullMode.Wait"/> (backpressure pura, zero pacchi persi).
/// </summary>
public sealed class PackageBuffer
{
    private readonly Channel<Package> _channel;
    private readonly ISimulationStats _stats;

    public PackageBuffer(int capacity, ISimulationStats stats)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentNullException.ThrowIfNull(stats);

        _stats = stats;

        // Channel bounded multi-produttore / multi-consumatore:
        // gestisce nativamente thread-safety, backpressure Wait e chiusura pulita.
        BoundedChannelOptions options = new(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<Package>(options);
    }

    /// <summary>
    /// Lettore asincrono utilizzato dagli operatori per svuotare il buffer.
    /// </summary>
    public ChannelReader<Package> Reader => _channel.Reader;

    /// <summary>
    /// Inserisce un pacco nel buffer rispettando il limite di capacità.
    /// Se il buffer è pieno, attende in modo asincrono (backpressure) finché si libera spazio
    /// oppure finché <paramref name="producerToken"/> viene annullato.
    /// </summary>
    public async ValueTask EnqueueAsync(Package package, CancellationToken producerToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        producerToken.ThrowIfCancellationRequested();

        // Percorso rapido: se c'è spazio libero, accoda subito senza registrare backpressure.
        Package timestamped = package with { EnqueuedTimestamp = Stopwatch.GetTimestamp() };
        if (_channel.Writer.TryWrite(timestamped))
        {
            return;
        }

        // Buffer pieno (o conteso): misura la durata effettiva dell'attesa di backpressure.
        long backpressureStart = Stopwatch.GetTimestamp();
        try
        {
            while (await _channel.Writer.WaitToWriteAsync(producerToken).ConfigureAwait(false))
            {
                // Imposta EnqueuedTimestamp al momento dell'ingresso effettivo in coda,
                // così il tempo di attesa in coda non include la backpressure del produttore.
                timestamped = package with { EnqueuedTimestamp = Stopwatch.GetTimestamp() };
                if (_channel.Writer.TryWrite(timestamped))
                {
                    return;
                }
            }

            throw new ChannelClosedException("Il buffer è stato chiuso in scrittura.");
        }
        finally
        {
            _stats.RecordBackpressure(Stopwatch.GetElapsedTime(backpressureStart));
        }
    }

    /// <summary>
    /// Chiude definitivamente il buffer lato scrittura, consentendo agli operatori
    /// di consumare tutti i pacchi già accodati prima di terminare.
    /// </summary>
    public void Complete(Exception? error = null)
    {
        _channel.Writer.TryComplete(error);
    }
}
