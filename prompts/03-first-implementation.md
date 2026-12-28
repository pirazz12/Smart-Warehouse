# Prompt 03 - Implementazione Models e Utilities

Basandoti su `docs/ARCHITECTURE.md` e sulle regole di `AGENTS.md`, implementa solo il primo blocco di codice C# (.NET 10) dentro `src/SmartWarehouse/`:

1. **`Models/`**:
   - `SimulationConfig.cs` (record con tutti i parametri validati della simulazione)
   - `Package.cs` (record con `Id`, `EntranceId`, `CreatedTimestamp`, `EnqueuedTimestamp`)
   - `ShutdownReason.cs` (enum: `PackageLimitReached`, `DurationLimitReached`, `UserCancelled`)
   - `SimulationReport.cs` (record immutabile con tutti i contatori, metriche, distribuzioni e proprietà `IsInvariantValid`)

2. **`Utilities/`**:
   - `ConsoleLogger.cs` (logger thread-safe che usa `System.Threading.Lock` per serializzare la scrittura su console con timestamp relativo)
   - `ConsoleMenu.cs` (menu testuale guidato con validazione robusta degli input e valori di default pronti all'uso)
   - `ReportPrinter.cs` (stampa chiara e ordinata del `SimulationReport` finale, inclusa la verifica esplicita dell'invariante)

Non implementare ancora `Services/`, `Workers/` né `Program.cs`.
Al termine verifica che il progetto compili senza errori né warning con `dotnet build`.