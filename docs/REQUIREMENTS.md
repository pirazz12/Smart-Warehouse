# Requisiti e Analisi del Progetto - SmartWarehouse

Questo documento raccoglie l'analisi preliminare, i requisiti, le problematiche di concorrenza, i rischi di deadlock, i costrutti .NET 10 scelti e le decisioni definitive concordate prima dell'avvio dell'implementazione.

---

## 1. Obiettivo e analisi del problema

**SmartWarehouse** è un'applicazione Console in **C#** con **.NET 10** che simula un centro logistico intelligente nel quale pacchi provenienti da diversi ingressi vengono smistati da operatori verso postazioni di smistamento a capacità limitata.

Il sistema modella un pattern **Produttore–Consumatore** con due vincoli reali di capacità:
1. Un **buffer di ingresso a capacità limitata** (numero massimo di pacchi in attesa in coda).
2. Un **pool unico di postazioni di smistamento con capacità totale limitata `K`** (numero massimo di pacchi lavorati simultaneamente).

### Flusso dei dati end-to-end

```mermaid
flowchart LR
    CFG["Menu configurazione iniziale"] --> P1["Ingresso 1 (Produttore)"]
    CFG --> P2["Ingresso 2..N (Produttori)"]
    P1 --> BUF["Buffer limitato (Wait)"]
    P2 --> BUF
    BUF --> O1["Operatore 1 (Consumatore)"]
    BUF --> O2["Operatore 2..M (Consumatori)"]
    O1 --> S["Pool postazioni di smistamento (capacità K)"]
    O2 --> S
    S --> STATS["Statistiche & Log thread-safe"]
    CT["Stop ingressi (Limite pacchi / Durata / Ctrl+C)"] -.-> P1
    CT -.-> P2
    STATS --> REP["Report finale"]
```

1. **Configurazione iniziale**: l'utente imposta tramite menu testuale i parametri principali (o conferma i valori predefiniti).
2. **Produzione concorrente**: `N` ingressi generano pacchi in modo indipendente e parallelo con ritardi variabili; ogni pacco possiede metadati minimi (ID univoco, ingresso di origine, timestamp di creazione, eventuale categoria/priorità).
3. **Accodamento con backpressure (`Wait`)**: ogni pacco viene inserito nel buffer condiviso. Se il buffer è pieno, l'ingresso attende in modo asincrono finché si libera spazio, senza perdere pacchi né saturare la memoria.
4. **Prelievo concorrente**: `M` operatori prelevano i pacchi dalla coda non appena disponibili.
5. **Smistamento su pool a capacità limitata**: l'operatore acquisisce uno slot dal pool unico di capacità `K`, esegue la lavorazione simulata in modo asincrono (misurando tempo di attesa e di servizio) e rilascia sempre lo slot al termine, anche in caso di eccezione.
6. **Terminazione e graceful shutdown**:
   - *Limite pacchi raggiunto*, *durata massima scaduta* o *`Ctrl+C` da parte dell'utente*: gli ingressi (produttori) interrompono immediatamente la generazione di nuovi pacchi.
   - Una volta terminati **tutti** i produttori, il buffer viene chiuso lato scrittura.
   - Gli operatori continuano a prelevare e smistare tutti i pacchi già presenti nel buffer fino allo **svuotamento completo** della coda.
7. **Report finale**: al termine dello svuotamento, il sistema stampa le statistiche aggregate di esecuzione.

---

## 2. Decisioni progettuali definitive

| # | Tema | Decisione approvata |
|---|---|---|
| 1 | **Politica di buffer pieno** | Solo modalità **`Wait`** (backpressure pura, **zero pacchi persi**). |
| 2 | **Postazioni di smistamento** | **Pool unico** con capacità totale `K`, gestito con `SemaphoreSlim`. |
| 3 | **Condizione di fine naturale** | **Entrambi configurabili**: numero totale di pacchi e/o durata massima in secondi (la generazione termina al primo limite raggiunto). |
| 4 | **Interruzione utente (`Ctrl+C`)** | **Chiusura immediata degli ingressi (produttori)** con **svuotamento completo** dei pacchi già presenti in coda da parte degli operatori (*graceful shutdown*). |

> **Nota di coerenza sui contatori:** poiché i produttori si fermano su limite/timeout/`Ctrl+C` e gli operatori drenano completamente il buffer, ogni pacco effettivamente inserito nel buffer viene sempre smistato (`accodati == smistati`). L'eventuale pacco non ancora accodato al momento dell'annullamento del produttore viene gestito in modo esplicito (senza alterare l'invariante della coda).

---

## 3. Requisiti funzionali (RF)

- **RF1 – Menu iniziale e validazione**: menu testuale con controllo degli input utente (nessun crash su valori non validi) e valori di default preimpostati.
- **RF2 – Parametri configurabili**:
  - numero ingressi (produttori);
  - numero operatori (consumatori);
  - capacità del buffer limitato;
  - capacità totale `K` del pool di postazioni di smistamento;
  - numero totale massimo di pacchi e/o durata massima in secondi (terminazione al primo limite raggiunto);
  - eventuali intervalli di ritardo per produzione e smistamento.
- **RF3 – Generazione concorrente**: più ingressi attivi contemporaneamente che producono pacchi con ID univoco.
- **RF4 – Buffer limitato in modalità `Wait`**: coda condivisa a capacità finita che applica backpressure ai produttori quando piena, senza scartare pacchi.
- **RF5 – Smistamento concorrente**: più operatori che prelevano e lavorano pacchi in parallelo.
- **RF6 – Pool unico di postazioni con capacità `K`**: accesso limitato agli slot di smistamento tramite semaforo asincrono.
- **RF7 – Arresto pulito (*graceful shutdown*)**: chiusura immediata dei produttori al verificarsi del primo tra: limite totale pacchi, scadenza della durata massima, pressione di `Ctrl+C`; completamento di tutti i pacchi già accodati prima dell'uscita.
- **RF8 – Osservabilità durante l'esecuzione**: log sintetico e leggibile a console senza righe sovrapposte o corrotte.
- **RF9 – Statistiche finali**: riepilogo con pacchi generati/accodati, smistati, eventuali pacchi annullati prima dell'accodamento, tempo totale, throughput (pacchi/s), tempi medi/massimi di attesa e lavorazione, metriche di backpressure e ripartizione per ingresso/operatore.

---

## 4. Requisiti non funzionali (RNF)

- **RNF1 – Thread-safety e integrità dei dati**: nessuna perdita silenziosa di pacchi, nessun doppio smistamento, invarianza verificabile dei contatori finali.
- **RNF2 – Assenza di deadlock e gestione dell'equità**: acquisizione disciplinata delle risorse condivise, rilascio garantito e assenza di blocchi permanenti.
- **RNF3 – Controllo della memoria**: buffer bounded che pone un limite superiore ai pacchi in attesa in memoria.
- **RNF4 – Efficienza delle attese**: operazioni di attesa non bloccanti sui thread del thread pool (nessun busy-waiting né attese sincrone bloccanti).
- **RNF5 – Chiarezza e modularità**: struttura semplice e leggibile organizzata in `Models`, `Services`, `Workers`, `Utilities` senza sovra-ingegnerizzazione.
- **RNF6 – Valore didattico**: scelte di concorrenza esplicite, commentate in italiano e facilmente osservabili variando i parametri di simulazione.

---

## 5. Principali problematiche di concorrenza

### Race condition
- **Statistiche e aggregati condivisi**: accessi simultanei a contatori, somme di tempi o collezioni per ingresso/operatore possono causare aggiornamenti persi o stati incoerenti.
- **Generazione ID univoci e controllo del limite totale pacchi**: più ingressi concorrenti devono prenotare l'ID/quota in modo atomico per evitare ID duplicati o superamento del limite totale configurato.
- **Output su console**: scritture concorrenti da più task possono produrre righe mescolate o illeggibili.
- **Chiusura del buffer**: il buffer deve essere chiuso lato scrittura **solo dopo** che tutti i produttori sono terminati, mai dal singolo produttore che finisce per primo.

### Backpressure
- Quando il ritmo complessivo di produzione supera la capacità effettiva di smaltimento (limitata da operatori o capacità `K` delle postazioni), il buffer si riempie.
- Con la politica scelta (**`Wait`**), i produttori rallentano e attendono spazio libero: la memoria resta limitata e non viene perso alcun pacco.
- È opportuno misurare eventi/tempi di attesa sul buffer pieno per rendere visibile il fenomeno nelle statistiche finali.

### Starvation
- In un unico buffer FIFO con pool unico di capacità `K`, il rischio di starvation è ridotto rispetto a sistemi con priorità multiple.
- Possono comunque verificarsi attese prolungate se alcuni operatori trovano ripetutamente il pool saturo o se i tempi di servizio variano molto.
- **Mitigazioni**: coda FIFO, tempi di lavorazione finiti e contenuti, rilascio tempestivo degli slot e tracciamento dei tempi massimi di attesa per individuare eventuali squilibri.

---

## 6. Possibili casi di deadlock e strategie di prevenzione

| Scenario di deadlock | Causa tipica | Strategia di prevenzione |
|---|---|---|
| **Attesa circolare su più risorse** | Lock annidati o acquisizione incrociata tra lock e semaforo. | Ogni operatore acquisisce **una sola risorsa** dal pool unico per pacco; nessun `lock` mantenuto durante `await` o durante l'attesa su semaforo/coda. |
| **Risorsa mai rilasciata** | Eccezione durante lo smistamento prima del rilascio dello slot nel pool. | Rilasciare sempre il `SemaphoreSlim` dentro un blocco `finally`. |
| **Consumatori bloccati in attesa eterna** | Tutti i produttori terminano (o vanno in errore), ma il buffer non viene chiuso lato scrittura. | Chiudere il canale in un blocco `finally` dopo il completamento di tutti i produttori. |
| **Produttori bloccati su buffer pieno durante l'arresto** | Un produttore resta fermo in scrittura durante `Ctrl+C`/timeout oppure i consumatori si fermano prima che la coda sia svuotata. | Separare il ciclo di vita: il `CancellationToken` di stop (`Ctrl+C` / timeout / limite pacchi) **ferma solo i produttori** (sbloccando eventuali scritture in attesa), mentre gli operatori restano attivi finché il canale chiuso non è completamente vuoto. |
| **Sync-over-async** | Uso di attese sincrone bloccanti su codice asincrono o `await` all'interno di `lock`. | Flusso asincrono end-to-end (`async`/`await`), evitando `.Wait()` e `.Result`. |
| **Cancellazione ignorata** | Task produttori che non passano il token alle attese (ritardi e scrittura sul buffer), impedendo l'arresto pulito. | Propagare il `CancellationToken` dei produttori a ogni ritardo e operazione di scrittura sul canale, gestendo correttamente `OperationCanceledException`. |

---

## 7. Costrutti di .NET 10 scelti e motivazione

- **`Task` e `async/await`**  
  Avviano e coordinano in modo concorrente produttori e consumatori (`Task.WhenAll`, ritardi non bloccanti con `Task.Delay`), evitando di bloccare inutilmente thread del sistema operativo durante le attese.

- **`Channel<T>` (bounded, `System.Threading.Channels`)**  
  Implementa il buffer limitato thread-safe configurato in modalità **`Wait`**. Risolve nativamente race condition, backpressure pura (zero pacchi persi), accesso multi-produttore/multi-consumatore e chiusura pulita lato scrittura con drenaggio completo lato lettura.

- **`SemaphoreSlim`**  
  Modella il pool unico di postazioni di smistamento con capacità totale `K`. Consente l'attesa asincrona (`WaitAsync`) senza bloccare thread del pool e garantisce il rispetto del limite massimo di lavorazioni simultanee (`Release()` sempre in `finally`).

- **`Interlocked`**  
  Gestisce in modo atomico e lock-free i contatori semplici (ID univoco del pacco, quota pacchi generati rispetto al limite massimo, totali accodati/smistati, contatore eventi di backpressure), evitando sia race condition sia overhead di lock.

- **`lock` (eventualmente tramite il tipo `Lock` disponibile in .NET 9/10)**  
  Limitato esclusivamente a sezioni critiche **brevi, sincrone e prive di `await`** per aggiornare stato composto (es. min/max/somma tempi o conteggi per ingresso/operatore) e per serializzare la stampa formattata su console.

- **`CancellationToken` (e `CancellationTokenSource`)**  
  Coordina l'arresto cooperativo e pulito degli **ingressi (produttori)** al verificarsi della prima condizione tra limite pacchi, durata massima (`CancelAfter`) e `Ctrl+C` (`Console.CancelKeyPress`). Gli operatori non vengono cancellati forzatamente, così da completare lo svuotamento del buffer in sicurezza.
