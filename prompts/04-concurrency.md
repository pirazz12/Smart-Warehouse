# Prompt 04 - Implementazione Concorrenza (Services, Workers e Program)

Basandoti su `docs/ARCHITECTURE.md` e sulle regole di `AGENTS.md`, implementa tutto il restante codice C# (.NET 10) dentro `src/SmartWarehouse/`:

1. **`Services/`**:
   - `PackageBuffer.cs`: wrapper su `Channel<Package>` bounded in modalità `Wait` (`FullMode = BoundedChannelFullMode.Wait`), con misurazione di eventi e durata della backpressure in `EnqueueAsync` e metodo `Complete()`.
   - `ISortingStationPool.cs` e `SortingStationPool.cs`: pool unico con capacità `K` basato su `SemaphoreSlim`, con `ExecuteWithSlotAsync` che rilascia sempre lo slot nel blocco `finally` (senza usare `producerToken` per garantire il draining).
   - `ISimulationStats.cs` e `SimulationStats.cs`: `TryReservePackageId` lock-free con `Interlocked.CompareExchange`, contatori atomici con `Interlocked` e aggregati composti/dizionari protetti da `System.Threading.Lock` (sezioni brevi, sincrone, senza `await`).
   - `WarehouseCoordinator.cs`: orchestrazione del ciclo di vita separando `producerCts` (collegato a `MaxPackages`, `MaxDuration` e `Ctrl+C`) dalla chiusura del canale (`buffer.Complete()` nel `finally` dopo `Task.WhenAll(producers)`), con attesa completa dei consumatori (`draining`) e registrazione atomica della prima `ShutdownReason` con `Interlocked.CompareExchange`.

2. **`Workers/`**:
   - `EntranceWorker.cs`: produttore che usa `Random.Shared`, prenota atomica l'ID, traccia il flag locale `enqueued` per garantire mutua esclusione tra `Enqueued` e `CancelledBeforeEnqueue`.
   - `OperatorWorker.cs`: consumatore che NON riceve `producerToken`, legge con `ReadAllAsync()`, usa `ISortingStationPool` e gestisce eventuali errori registrando `Failed`.

3. **`Program.cs`**:
   - Entry point asincrono (`Main`): acquisisce la configurazione con `ConsoleMenu`, registra `Console.CancelKeyPress` (`e.Cancel = true`), avvia `WarehouseCoordinator.RunAsync(...)` e stampa il report finale tramite `ReportPrinter`.

Al termine verifica che il progetto compili senza errori né warning con `dotnet build src/SmartWarehouse/SmartWarehouse.csproj`.