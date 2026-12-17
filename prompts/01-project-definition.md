# Prompt 01 - Definizione del progetto

Voglio sviluppare un'applicazione Console in C# con .NET 10 chiamata **SmartWarehouse**.

L'obiettivo è simulare un centro logistico nel quale pacchi provenienti da diversi ingressi vengono smistati da operatori verso postazioni con capacità limitata.

Il sistema deve gestire:
- Generazione concorrente dei pacchi da più ingressi (produttori).
- Buffer/code di ingresso con capacità limitata.
- Operatori concorrenti che prelevano e smistano i pacchi (consumatori).
- Postazioni di smistamento con risorse limitate.
- Menu testuale iniziale per configurare i parametri principali (es. numero ingressi, operatori, capacità buffer, durata/numero pacchi).
- Possibilità di interrompere la simulazione in modo pulito.
- Statistiche finali di esecuzione.

Prima di scrivere qualsiasi riga di codice:
1. Analizza il problema e descrivi il flusso dei dati.
2. Individua i requisiti funzionali e non funzionali.
3. Individua le principali problematiche di concorrenza (race condition, backpressure, starvation).
4. Evidenzia i possibili casi di deadlock e come prevenirli.
5. Proponi quali costrutti di .NET 10 utilizzare (`Task`, `async/await`, `Channel<T>`, `SemaphoreSlim`, `Interlocked`/`lock`, `CancellationToken`).

Per ora NON scrivere codice. Voglio prima discutere e approvare l'analisi.