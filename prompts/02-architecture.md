# Prompt 02 - Progettazione dell'architettura

Basandoti su `docs/REQUIREMENTS.md` e sulle decisioni approvate:
- Buffer limitato con backpressure `Wait` (`Channel<T>`).
- Pool unico di postazioni di smistamento con capacità `K` (`SemaphoreSlim`).
- Fine naturale configurabile (numero massimo di pacchi e/o durata massima in secondi).
- Interruzione utente (`Ctrl+C`) con **graceful shutdown / draining**: chiusura immediata dei produttori, chiusura in scrittura del canale e svuotamento dei pacchi già presenti in coda da parte degli operatori.

Prima di scrivere codice C#:
1. Definisci l'architettura delle classi suddividendole nelle cartelle esistenti: `Models/`, `Services/`, `Workers/`, `Utilities/`.
2. Per ogni classe/interfaccia indica responsabilità principale, dati/metodi essenziali e dipendenze.
3. Descrivi con uno schema testuale (ASCII) il ciclo di vita completo dei task: avvio, produzione, consumo, `Ctrl+C` (separazione tra token dei produttori e token/chiusura dei consumatori), completamento e stampa statistiche.
4. Spiega nel dettaglio come garantisci l'invarianza dei contatori (`generati = smistati + residui/annullati`) con `Interlocked` e `Lock`.
5. Salva il progetto architetturale in `docs/ARCHITECTURE.md`.

Per ora NON scrivere ancora codice C#. Voglio prima rivedere e approvare l'architettura.