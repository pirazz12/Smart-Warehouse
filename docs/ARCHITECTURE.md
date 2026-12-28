# Architettura del Progetto - SmartWarehouse

Questo documento definisce l'architettura software di **SmartWarehouse** sulla base dei requisiti e delle decisioni approvate in [REQUIREMENTS.md](REQUIREMENTS.md):
- Buffer limitato con backpressure pura **`Wait`** (`Channel<T>`).
- **Pool unico** di postazioni di smistamento con capacità totale `K` (`SemaphoreSlim`).
- Fine naturale configurabile (**numero massimo di pacchi** e/o **durata massima in secondi**, al primo limite raggiunto).
- Interruzione utente (**`Ctrl+C`**) con ***graceful shutdown / draining***: stop immediato dei produttori, chiusura in scrittura del canale e svuotamento completo dei pacchi già accodati da parte degli operatori.

> **Stato:** Progetto architetturale pronto per revisione. Nessun codice C# è stato ancora scritto.

---

## 1. Panoramica e organizzazione delle cartelle

L'architettura mantiene una separazione chiara delle responsabilità (principi SOLID di base) evitando astrazioni superflue:

```text
src/SmartWarehouse/
├── Program.cs                        # Entry point e composition root
├── Models/
│   ├── SimulationConfig.cs           # Parametri validati della simulazione
│   ├── Package.cs                    # Unità di lavoro (pacco) in transito
│   ├── ShutdownReason.cs             # Enum del motivo di arresto produzione
│   └── SimulationReport.cs           # Snapshot immutabile delle statistiche finali
├── Services/
│   ├── PackageBuffer.cs              # Wrapper su Channel<Package> bounded (Wait)
│   ├── ISortingStationPool.cs        # Contratto del pool unico di postazioni
│   ├── SortingStationPool.cs         # Implementazione basata su SemaphoreSlim
│   ├── ISimulationStats.cs           # Contratto raccolta metriche thread-safe
│   ├── SimulationStats.cs            # Implementazione con Interlocked e Lock
│   └── WarehouseCoordinator.cs       # Orchestratore ciclo di vita e draining
├── Workers/
│   ├── EntranceWorker.cs             # Ingresso (produttore concorrente)
│   └── OperatorWorker.cs             # Operatore (consumatore concorrente)
└── Utilities/
    ├── ConsoleMenu.cs                # Acquisizione e validazione parametri da console
    ├── ConsoleLogger.cs              # Scrittura log formattati e thread-safe
    └── ReportPrinter.cs              # Formattazione e stampa del report finale
```

---

## 2. Dettaglio delle classi e interfacce

### Entry point (`src/SmartWarehouse/`)

#### `Program`
- **Responsabilità principale:** punto di ingresso asincrono (`Main`); collega configurazione, logger, gestore `Ctrl+C`, coordinatore e stampa finale.
- **Dati/metodi essenziali:** metodo `Main` che invoca `ConsoleMenu`, registra l'handler `Console.CancelKeyPress` (con `e.Cancel = true` per impedire la terminazione brusca del processo e consentire il *graceful shutdown*), avvia `WarehouseCoordinator.RunAsync(...)` e passa il `SimulationReport` a `ReportPrinter`.
- **Dipendenze:** `ConsoleMenu`, `ConsoleLogger`, `WarehouseCoordinator`, `ReportPrinter`.

---

### `Models/`

#### `SimulationConfig` *(record)*
- **Responsabilità principale:** contenere i parametri immutabili e validati scelti dall'utente.
- **Dati essenziali:**
  - `EntranceCount` (numero ingressi / produttori, `>= 1`)
  - `OperatorCount` (numero operatori / consumatori, `>= 1`)
  - `BufferCapacity` (capacità massima del `Channel<Package>`, `>= 1`)
  - `SortingCapacity` (capacità totale `K` del pool di postazioni, `>= 1`)
  - `MaxPackages` (`int?`, limite opzionale pacchi totali; `null` = nessun limite)
  - `MaxDuration` (`TimeSpan?`, limite opzionale durata produzione; `null` = nessun limite)
  - `MinProduceDelayMs`, `MaxProduceDelayMs` (intervallo ritardo generazione pacchi)
  - `MinSortDelayMs`, `MaxSortDelayMs` (intervallo ritardo smistamento)
  - `EnableVerboseLogs` (`bool`, abilita/disabilita log dettagliati per singolo pacco)
- **Vincolo di validazione:** almeno uno tra `MaxPackages` e `MaxDuration` è consigliato (in alternativa la simulazione gira fino a `Ctrl+C`, opzione valida se comunicata chiaramente nel menu).
- **Dipendenze:** nessuna.

#### `Package` *(record)*
- **Responsabilità principale:** rappresentare un singolo pacco che attraversa il magazzino.
- **Dati essenziali:**
  - `Id` (`int`, univoco e sequenziale)
  - `EntranceId` (`int`, ingresso di origine)
  - `CreatedTimestamp` (`long`, timestamp monotonico ottenuto via `Stopwatch.GetTimestamp()` per misurare latenze senza subire salti dell'orologio di sistema)
  - `EnqueuedTimestamp` (`long`, valorizzato all'ingresso effettivo nel buffer per misurare con precisione il tempo di attesa in coda)
- **Dipendenze:** nessuna.

#### `ShutdownReason` *(enum)*
- **Responsabilità principale:** identificare in modo esplicito la **prima** causa che ha fermato la generazione dei pacchi.
- **Valori:** `PackageLimitReached`, `DurationLimitReached`, `UserCancelled`.
- **Dipendenze:** nessuna.

#### `SimulationReport` *(record)*
- **Responsabilità principale:** snapshot immutabile e coerente delle statistiche calcolate al termine dello svuotamento.
- **Dati essenziali:**
  - `ShutdownReason`, `ElapsedDuration`
  - Contatori globali: `TotalGenerated`, `TotalEnqueued`, `TotalSorted`, `TotalCancelledBeforeEnqueue`, `TotalFailed`
  - Verifica invariante: `IsInvariantValid` (`bool`, controlla `TotalGenerated == TotalSorted + TotalCancelledBeforeEnqueue + TotalFailed`)
  - Metriche di backpressure: `BackpressureEvents`, `TotalBackpressureWaitMs`, `MaxBackpressureWaitMs`
  - Metriche di latenza e servizio: `AvgQueueWaitMs`, `MaxQueueWaitMs`, `AvgStationWaitMs`, `MaxStationWaitMs`, `AvgSortDurationMs`
  - Throughput: `ThroughputPackagesPerSecond`
  - Distribuzioni: `PackagesByEntrance` (`IReadOnlyDictionary<int, int>`), `PackagesByOperator` (`IReadOnlyDictionary<int, int>`)
- **Dipendenze:** `ShutdownReason`.

---

### `Services/`

#### `PackageBuffer`
- **Responsabilità principale:** incapsulare il `Channel<Package>` bounded configurato in modalità **`Wait`** e misurare gli eventi di backpressure durante l'inserimento.
- **Dati/metodi essenziali:**
  - Campo interno: `Channel<Package>` creato con `BoundedChannelOptions(capacity)` (`FullMode = Wait`, `SingleReader = false`, `SingleWriter = false`).
  - Proprietà `Reader` (`ChannelReader<Package>`) per la lettura asincrona multi-consumatore.
  - `EnqueueAsync(Package package, CancellationToken producerToken)`: prova prima `Writer.TryWrite(package)` (percorso rapido senza attesa); se ritorna `false` il buffer è pieno, quindi misura il tempo trascorso e attende con `Writer.WriteAsync(package, producerToken)`, notificando a `ISimulationStats` l'evento e la durata della backpressure.
  - `Complete(Exception? error = null)`: chiude definitivamente il canale lato scrittura (`Writer.TryComplete(error)`).
- **Perché questo costrutto:** `Channel<T>` gestisce nativamente accesso multi-produttore/multi-consumatore, backpressure pura (`Wait`, zero pacchi persi) e chiusura pulita lato scrittura con drenaggio completo lato lettura, eliminando il rischio di race condition di una coda scritta manualmente.
- **Dipendenze:** `ISimulationStats`.

#### `ISortingStationPool` *(interfaccia)*
- **Responsabilità principale:** astrarre l'accesso limitato al pool unico di postazioni di smistamento, favorendo disaccoppiamento e testabilità.
- **Metodi essenziali:**
  - `ExecuteWithSlotAsync(Func<Task> sortAction)`: attende uno slot libero, esegue `sortAction`, rilascia sempre lo slot e restituisce i tempi misurati (`WaitDuration`, `ServiceDuration`).
  - Proprietà `MaxCapacity` (`int`) e `AvailableSlots` (`int`).
- **Dipendenze:** nessuna.

#### `SortingStationPool` *(implementa `ISortingStationPool`, `IDisposable`)*
- **Responsabilità principale:** applicare il limite massimo di `K` lavorazioni simultanee sul pool unico.
- **Dati/metodi essenziali:**
  - Campo interno: `SemaphoreSlim(initialCount: K, maxCount: K)`.
  - `ExecuteWithSlotAsync(Func<Task> sortAction)`: misura l'attesa con `Stopwatch`, esegue `await _semaphore.WaitAsync()` (**senza** il `producerToken`, affinché i pacchi già nel buffer possano essere drenati fino al termine), poi dentro `try` esegue `await sortAction()` misurando la durata del servizio e dentro `finally` chiama `_semaphore.Release()`.
  - `Dispose()`: rilascia il `SemaphoreSlim` al termine della simulazione.
- **Perché questo costrutto:** `SemaphoreSlim` impone il vincolo di capacità `K` con attesa asincrona non bloccante (`WaitAsync`). Incapsulare `WaitAsync` e `Release` dentro un unico metodo con `try/finally` rende impossibile dimenticare un rilascio e previene deadlock da risorsa bloccata.
- **Dipendenze:** `ISortingStationPool`.

#### `ISimulationStats` *(interfaccia)*
- **Responsabilità principale:** definire il contratto centralizzato per la prenotazione atomica degli ID, la registrazione delle metriche concorrenti e la generazione del report finale.
- **Metodi essenziali:**
  - `TryReservePackageId(int? maxPackages, out int packageId)`
  - `RecordEnqueued()`
  - `RecordCancelledBeforeEnqueue()`
  - `RecordBackpressure(TimeSpan waitDuration)`
  - `RecordSorted(int entranceId, int operatorId, TimeSpan queueWait, TimeSpan stationWait, TimeSpan sortDuration)`
  - `RecordFailed(int entranceId, int operatorId)`
  - `BuildReport(ShutdownReason reason, TimeSpan elapsed)`
- **Dipendenze:** `SimulationReport`, `ShutdownReason`.

#### `SimulationStats` *(implementa `ISimulationStats`)*
- **Responsabilità principale:** raccogliere e aggregare contatori e tempi in modo completamente thread-safe.
- **Dati/metodi essenziali:**
  - Contatori scalari aggiornati con **`Interlocked`** (dettaglio completo nella sezione 4).
  - Stato composto (somme e massimi di latenza, dizionari per ingresso e per operatore) protetto da **`System.Threading.Lock`** (introdotto in .NET 9/10) su sezioni critiche brevi, sincrone e prive di `await`.
  - `BuildReport(...)`: costruisce lo snapshot `SimulationReport` e verifica esplicitamente l'invariante dei contatori.
- **Perché questi costrutti:** `Interlocked` evita race condition e overhead di lock su singoli interi ad alta frequenza; `Lock` garantisce coerenza atomica su aggiornamenti multi-campo e collezioni non thread-safe senza rischio di deadlock perché non viene mai trattenuto durante operazioni asincrone.
- **Dipendenze:** `ISimulationStats`, `SimulationReport`, `ShutdownReason`.

#### `WarehouseCoordinator`
- **Responsabilità principale:** creare e collegare i servizi e i worker, separare i cicli di vita di produttori e consumatori, coordinare lo stop pulito e il drenaggio finale.
- **Dati/metodi essenziali:**
  - `RunAsync(CancellationToken externalStopToken)`:
    - crea un `CancellationTokenSource` dedicato **esclusivamente ai produttori** (`producerCts`), collegato a `externalStopToken` (`Ctrl+C`) e, se impostato, a `CancelAfter(config.MaxDuration)`;
    - gestisce un campo `_shutdownReason` (int) scritto **una sola volta** tramite `Interlocked.CompareExchange` così da preservare la *prima* causa di stop in caso di eventi quasi simultanei (es. timeout e `Ctrl+C` nello stesso istante);
    - istanzia `PackageBuffer`, `SortingStationPool`, `SimulationStats`, `OperatorWorker[]` e `EntranceWorker[]`;
    - avvia prima i task degli operatori, poi i task degli ingressi;
    - attende `Task.WhenAll(producerTasks)` dentro `try`, chiude il buffer con `buffer.Complete()` dentro `finally`;
    - attende `Task.WhenAll(consumerTasks)` fino allo svuotamento totale della coda;
    - ferma il cronometro globale e restituisce `stats.BuildReport(...)`.
- **Perché questi costrutti:** `Task` e `async/await` coordinano l'esecuzione concorrente senza occupare thread durante le attese; la separazione tra `producerCts` e chiusura del canale (`Complete()`) garantisce il *graceful shutdown* senza bloccare né produttori né consumatori.
- **Dipendenze:** `SimulationConfig`, `ConsoleLogger`, `PackageBuffer`, `SortingStationPool`, `SimulationStats`, `EntranceWorker`, `OperatorWorker`.

---

### `Workers/`

#### `EntranceWorker` *(produttore)*
- **Responsabilità principale:** simulare un ingresso che genera pacchi concorrenti fino a quando riceve il segnale di arresto della produzione.
- **Dati/metodi essenziali:**
  - Identificativo `EntranceId`, riferimento a `PackageBuffer`, `ISimulationStats`, `ConsoleLogger`, `SimulationConfig`, callback `onPackageLimitReached` (invocata al raggiungimento di `MaxPackages`).
  - `RunAsync(CancellationToken producerToken)`:
    1. Attende il ritardo casuale (`Task.Delay` con `producerToken`).
    2. Chiama `stats.TryReservePackageId(config.MaxPackages, out var id)`. Se ritorna `false`, notifica il raggiungimento del limite (`ShutdownReason.PackageLimitReached`), cancella `producerCts` e termina.
    3. Crea `Package` e imposta un flag locale `bool enqueued = false`.
    4. Invoca `await buffer.EnqueueAsync(package, producerToken)`. Solo a completamento riuscito imposta `enqueued = true` e chiama `stats.RecordEnqueued()`.
    5. Nel blocco `catch (OperationCanceledException)` (se `!enqueued`) chiama `stats.RecordCancelledBeforeEnqueue()`. Nel blocco `catch (Exception)` imprevisto (se `!enqueued`) chiama comunque `stats.RecordCancelledBeforeEnqueue()` o `RecordFailed`, così nessun ID riservato va mai perso.
- **Nota sulla generazione casuale:** utilizza `Random.Shared` (thread-safe in .NET) invece di un'istanza `Random` condivisa manualmente.
- **Dipendenze:** `PackageBuffer`, `ISimulationStats`, `ConsoleLogger`, `SimulationConfig`.

#### `OperatorWorker` *(consumatore)*
- **Responsabilità principale:** prelevare i pacchi dal buffer e smistarli utilizzando uno slot del pool unico, continuando finché la coda non è sia chiusa sia vuota.
- **Dati/metodi essenziali:**
  - Identificativo `OperatorId`, riferimento a `PackageBuffer`, `ISortingStationPool`, `ISimulationStats`, `ConsoleLogger`, `SimulationConfig`.
  - `RunAsync()` (**non** riceve `producerToken`!):
    1. Itera con `await foreach (var package in buffer.Reader.ReadAllAsync())`.
    2. Calcola `queueWait` usando `Stopwatch.GetElapsedTime(package.EnqueuedTimestamp)`.
    3. Invoca `await sortingPool.ExecuteWithSlotAsync(() => Task.Delay(sortDelayMs))`.
    4. Registra il completamento con `stats.RecordSorted(...)` e scrive il log sintetico.
    5. In caso di eccezione imprevista durante la lavorazione di un singolo pacco, logga l'errore e chiama `stats.RecordFailed(package.EntranceId, operatorId)` così il pacco resta tracciato nell'invariante.
- **Dipendenze:** `PackageBuffer`, `ISortingStationPool`, `ISimulationStats`, `ConsoleLogger`, `SimulationConfig`.

---

### `Utilities/`

#### `ConsoleMenu`
- **Responsabilità principale:** interagire con l'utente all'avvio per raccogliere e validare i parametri della simulazione, offrendo valori predefiniti pronti all'uso.
- **Metodi essenziali:** `PromptForConfig()` che restituisce `SimulationConfig` validata.
- **Dipendenze:** `SimulationConfig`.

#### `ConsoleLogger`
- **Responsabilità principale:** emettere log leggibili e non sovrapposti da più task concorrenti, con timestamp relativo dall'avvio.
- **Dati/metodi essenziali:** `Lock` dedicato per serializzare la scrittura su `Console`; metodi `LogInfo(...)`, `LogEvent(...)` (rispetta `EnableVerboseLogs`), `LogWarning(...)`, `LogError(...)`.
- **Perché questo costrutto:** senza serializzazione esplicita con `Lock`, scritture simultanee possono mescolare caratteri o colori tra righe provenienti da thread diversi.
- **Dipendenze:** nessuna.

#### `ReportPrinter`
- **Responsabilità principale:** presentare in modo chiaro e tabellare il `SimulationReport` finale, includendo la verifica esplicita dell'invariante dei contatori.
- **Metodi essenziali:** `Print(SimulationReport report)`.
- **Dipendenze:** `SimulationReport`.

---

## 3. Ciclo di vita completo dei task (Schema ASCII)

Lo schema seguente evidenzia la **separazione netta** tra il token che arresta i produttori (`producerToken`) e la chiusura naturale dei consumatori (`buffer.Complete()` + svuotamento della coda):

```text
+----------------------------------------------------------------------------+
| AVVIO (Program.Main)                                                       |
|  1. ConsoleMenu.PromptForConfig() -> SimulationConfig                      |
|  2. Registra Console.CancelKeyPress (e.Cancel = true -> externalStopCts)   |
|  3. WarehouseCoordinator.RunAsync(externalStopCts.Token)                   |
+----------------------------------------------------------------------------+
                                      |
                                      v
+----------------------------------------------------------------------------+
| INIZIALIZZAZIONE (WarehouseCoordinator)                                    |
|  - PackageBuffer (Channel<Package> bounded, FullMode = Wait)               |
|  - SortingStationPool (SemaphoreSlim, capacità = K)                        |
|  - SimulationStats (contatori Interlocked + aggregati con Lock)            |
|  - producerCts = CreateLinkedTokenSource(externalStopToken)                |
|    (se MaxDuration != null -> producerCts.CancelAfter(MaxDuration))        |
|  - Stopwatch.Start()                                                       |
+----------------------------------------------------------------------------+
                        |                             |
          (avvio prima) |                             | (avvio dopo)
                        v                             v
+---------------------------------+     +------------------------------------+
| OPERATORI (M Task Consumatori)  |     | INGRESSI (N Task Produttori)       |
| NESSUN producerToken!           |     | Ricevono producerCts.Token         |
|                                 |     |                                    |
| Loop ReadAllAsync():            |     | Loop finché !producerToken.IsCanc: |
|  1. Attende pacco da buffer     |     |  1. Task.Delay(produceDelay, tok)  |
|  2. Misura QueueWait            |     |  2. TryReservePackageId(MaxPkg)    |
|  3. pool.ExecuteWithSlotAsync:  |     |     - false -> SetReason(PkgLimit) |
|     - SemaphoreSlim.WaitAsync() |     |                producerCts.Cancel()|
|     - try: Task.Delay(sortDelay)|     |     - true  -> Generated++         |
|     - finally: Release()        |     |  3. buffer.EnqueueAsync(pkg, tok)  |
|  4. stats.RecordSorted(...)     |     |     - se pieno: Wait (backpressure)|
|  (esce SOLO quando canale       |     |     - ok -> Enqueued++             |
|   è chiuso E vuoto)             |     |     - OCE -> CancelledBeforeEnq++  |
+---------------------------------+     +------------------------------------+
                        ^                             |
                        |      pacchi nel buffer      |
                        +------[ Channel (Wait) ]<----+
                                                      |
        +---------------------------------------------+
        | EVENTO DI STOP (vince il primo tramite Interlocked.CompareExchange):
        |   [A] Limite pacchi raggiunto -> ShutdownReason.PackageLimitReached
        |   [B] Scadenza MaxDuration    -> ShutdownReason.DurationLimitReached
        |   [C] Pressione Ctrl+C        -> ShutdownReason.UserCancelled
        |                                             |
        | Azione: producerCts.Cancel()                |
        |   -> Sblocca IMMEDIATAMENTE Task.Delay      |
        |      e WriteAsync eventualmente in Wait     |
        |   -> NON cancella gli Operatori!            |
        +---------------------------------------------+
                                                      |
                                                      v
+----------------------------------------------------------------------------+
| CHIUSURA PRODUTTORI E CHIUSURA CANALE                                      |
|  try     { await Task.WhenAll(producerTasks); }                            |
|  finally { buffer.Complete(); }   <-- Chiuso SOLO dopo TUTTI i produttori! |
+----------------------------------------------------------------------------+
                                      |
                                      v
+----------------------------------------------------------------------------+
| DRAINING COMPLETO (GRACEFUL SHUTDOWN)                                      |
|  - Il canale non accetta nuovi pacchi ma espone tutti quelli già accodati. |
|  - Gli Operatori continuano a prelevare e smistare tramite SemaphoreSlim   |
|    finché la coda non è COMPLETAMENTE VUOTA.                               |
|  - ReadAllAsync() termina naturalmente su ogni Operatore.                  |
|  - await Task.WhenAll(consumerTasks);                                      |
+----------------------------------------------------------------------------+
                                      |
                                      v
+----------------------------------------------------------------------------+
| FINALIZZAZIONE E REPORT                                                    |
|  1. Stopwatch.Stop()                                                       |
|  2. report = stats.BuildReport(shutdownReason, elapsed)                    |
|     (include verifica IsInvariantValid: generati = smistati + annull./err.)|
|  3. ReportPrinter.Print(report)                                            |
|  4. Dispose di SortingStationPool e CancellationTokenSource                |
+----------------------------------------------------------------------------+
```

### Perché questo schema previene deadlock in chiusura
- **Se `Ctrl+C` arriva mentre il buffer è pieno:** i produttori fermi in `WriteAsync(..., producerToken)` escono subito con `OperationCanceledException`, incrementano `CancelledBeforeEnqueue` e terminano. Intanto gli operatori non sono cancellati, quindi continuano a svuotare il buffer.
- **Mancata chiusura del canale:** il `buffer.Complete()` è eseguito nel blocco `finally` dopo `await Task.WhenAll(producerTasks)`, garantendo che i consumatori non restino mai appesi anche in caso di errore imprevisto di un produttore.
- **Doppio trigger simultaneo (es. timeout e `Ctrl+C`):** `Interlocked.CompareExchange` assicura che venga registrata una sola `ShutdownReason` coerente (la prima che scatta).

---

## 4. Garanzia dell'invarianza dei contatori (`Interlocked` e `Lock`)

L'obiettivo è garantire in ogni esecuzione la seguente relazione esatta tra i contatori:

- **Invariante generale a fine simulazione:**  
  `TotalGenerated == TotalSorted + TotalCancelledBeforeEnqueue + TotalFailed`
- **Invariante di coda (con *graceful shutdown*):**  
  `TotalEnqueued == TotalSorted + TotalFailed` (con `TotalFailed == 0` in condizioni normali, quindi **ogni pacco accodato viene smistato: zero pacchi persi**).

### Stato possibile di ogni pacco (macchina a stati)

Ogni ID prenotato attraversa esattamente uno dei percorsi terminali mutualmente esclusivi:

```text
[ID prenotato: Generated + 1]
         |
         +--> (Cancellato o errore PRIMA dell'inserimento nel buffer)
         |       --> CancelledBeforeEnqueue + 1   [Stato terminale]
         |
         +--> (Scrittura riuscita nel Channel: Enqueued + 1)
                 |
                 +--> (Operatore completa lo smistamento)
                 |       --> Sorted + 1           [Stato terminale]
                 |
                 +--> (Eccezione imprevista nell'operatore)
                         --> Failed + 1           [Stato terminale]
```

### Ruolo specifico di `Interlocked` (percorso caldo lock-free)

`Interlocked` protegge le operazioni atomiche sui singoli valori numerici:

1. **Prenotazione atomica ID + rispetto di `MaxPackages` (`TryReservePackageId`)**:
   - Si usa un ciclo lock-free con `Interlocked.CompareExchange` sul contatore `_generated`.
   - Se `maxPackages` è impostato e il valore corrente è già `>= maxPackages`, il metodo restituisce `false` senza incrementare.
   - Altrimenti tenta lo scambio atomico `current -> current + 1`; se un altro ingresso ha anticipato lo scambio, riprova immediatamente.
   - **Effetto garantito:** gli ID sono sempre **univoci** (`1..N`), il limite `MaxPackages` non può mai essere superato e **`_generated` riflette esattamente il numero di pacchi prenotati**, senza finestre di race condition tra controllo del limite e assegnazione dell'ID.
2. **Contatori di stato mutualmente esclusivi**:
   - `_enqueued`: incrementato con `Interlocked.Increment` **solo dopo** che `EnqueueAsync` è terminato senza eccezioni.
   - `_cancelledBeforeEnqueue`: incrementato con `Interlocked.Increment` nel ramo `catch` dell'`EntranceWorker` **solo se** il flag locale `enqueued` è ancora `false`. Poiché in `Channel<T>` un'operazione `WriteAsync` che lancia `OperationCanceledException` **non** inserisce l'elemento nel buffer, i due rami sono rigorosamente esclusivi.
   - `_sorted`: incrementato con `Interlocked.Increment` quando l'operatore conclude lo smistamento.
   - `_failed`: incrementato con `Interlocked.Increment` solo se l'operatore incontra un'eccezione imprevista durante la lavorazione di un pacco già estratto dalla coda.
   - `_backpressureEvents`: incrementato con `Interlocked.Increment` quando `TryWrite` fallisce e si entra in attesa `Wait`.
3. **Prima causa di arresto (`_shutdownReason`)**:
   - Memorizzata come `int` inizializzato a `-1` e scritta tramite `Interlocked.CompareExchange` (sostituisce solo se vale `-1`).

### Ruolo specifico di `Lock` (`System.Threading.Lock`)

`Interlocked` è ideale per singoli contatori, ma **non basta da solo** quando bisogna aggiornare più dati correlati in modo coerente o leggere uno snapshot consistente di più campi contemporaneamente. Qui entra in gioco `Lock`:

1. **Aggiornamento atomico degli aggregati composti**:
   - Dentro `RecordSorted(...)`: somma e massimo di `queueWait`, `stationWait`, `sortDuration`, e incremento dei dizionari `PackagesByEntrance[entranceId]` e `PackagesByOperator[operatorId]`.
   - Dentro `RecordBackpressure(...)`: somma e massimo del tempo di attesa per buffer pieno.
2. **Lettura coerente in `BuildReport(...)`**:
   - A fine esecuzione tutti i task sono già terminati (`await Task.WhenAll`), quindi non esistono più scrittori attivi; acquisire comunque il `Lock` rende `BuildReport()` sicuro anche qualora in futuro si volesse leggere uno snapshot parziale *durante* la simulazione.
3. **Serializzazione output console (`ConsoleLogger`)**:
   - Un `Lock` separato da quello delle statistiche garantisce che ogni riga di log sia atomica e mai mescolata con un'altra.
4. **Regola ferrea anti-deadlock**:
   - Ogni `Lock` protegge **solo operazioni in memoria, brevi e sincrone** (mai `await`, mai `Task.Delay`, mai attese su `Channel<T>` o `SemaphoreSlim`, mai acquisizione di un altro `Lock` annidato).

---

## 5. Riepilogo prevenzione deadlock e race condition

| Rischio | Punto dell'architettura che lo previene |
|---|---|
| Race condition su ID o superamento `MaxPackages` | `SimulationStats.TryReservePackageId` con `Interlocked.CompareExchange` |
| Race condition su contatori/dizionari | `Interlocked` per scalari, `Lock` per aggregati composti e dizionari |
| Race condition su chiusura canale | `buffer.Complete()` chiamato una sola volta nel `finally` di `WarehouseCoordinator` dopo `Task.WhenAll(producers)` |
| Race condition su `ShutdownReason` | `Interlocked.CompareExchange` (vale solo la prima causa) |
| Perdita pacchi durante `Ctrl+C` | `producerToken` ferma solo gli ingressi; gli operatori drenano il canale fino a svuotamento |
| Produttore bloccato su buffer pieno durante stop | `WriteAsync(package, producerToken)` sblocca subito il produttore su cancellazione |
| Slot `SemaphoreSlim` mai rilasciato | `SortingStationPool.ExecuteWithSlotAsync` rilascia sempre nel blocco `finally` |
| Lock annidati o trattenuti durante `await` | Due `Lock` indipendenti (`SimulationStats` e `ConsoleLogger`), solo sezioni brevi e sincrone |
| Righe di console sovrapposte | `ConsoleLogger` con `Lock` dedicato |

---

## 6. Note per la fase successiva (implementazione)

Una volta approvata questa architettura, potremo procedere in modo incrementale secondo le regole di progetto (modelli e utility -> servizi -> worker -> coordinatore e menu -> verifica con `dotnet build` e test di esecuzione con diversi scenari di carico e `Ctrl+C`).
