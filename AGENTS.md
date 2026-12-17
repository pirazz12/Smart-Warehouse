\# AGENTS.md - SmartWarehouse



\## Contesto del progetto

Applicazione Console in \*\*C#\*\* con \*\*.NET 10\*\* che simula un centro logistico intelligente (\*\*SmartWarehouse\*\*).

Obiettivo didattico: applicare e comprendere concretamente la programmazione concorrente, asincrona e la sincronizzazione.



\## Stack tecnologico

\- Linguaggio: C#

\- Framework: .NET 10

\- Tipologia: Applicazione Console

\- Struttura: `src/SmartWarehouse/` (`Models`, `Services`, `Workers`, `Utilities`)



\## Regole di lavoro per l'agente AI

1\. \*\*Lingua:\*\* Rispondi e documenta sempre in italiano. Commenti nel codice in italiano.

2\. \*\*Niente sovra-ingegnerizzazione:\*\* Mantieni il codice chiaro, modulare e leggibile (principi SOLID di base, funzioni piccole e mirate).

3\. \*\*Sviluppo incrementale:\*\* Non scrivere tutto il progetto in un'unica risposta. Procedi a piccoli step e chiedi conferma prima di passare alla fase successiva.

4\. \*\*Spiegazione obbligatoria:\*\* Per ogni meccanismo di concorrenza o sincronizzazione introdotto (`Task`, `async/await`, `Channel<T>`, `SemaphoreSlim`, `lock`, `Interlocked`, `CancellationToken`), spiega brevemente \*perché\* è stato scelto e quali problemi risolve (race condition, deadlock, starvation).

5\. \*\*Verifica:\*\* Dopo ogni modifica al codice, indica il comando per compilare (`dotnet build`) e testare il comportamento.

6\. \*\*Documentazione:\*\* Quando richiesto, aggiorna i file in `docs/` (`REQUIREMENTS.md`, `ARCHITECTURE.md`, `EXPERIMENTS.md`, `AI\_USAGE.md`).

