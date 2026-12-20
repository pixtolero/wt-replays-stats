# WT Replays Stats

[English](README.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md) | **Italiano** | [Русский](README.ru.md)

Applicazione Windows (WPF, .NET 8) che analizza i tuoi replay di War Thunder
(`.wrpl`) e produce **statistiche di matchmaking**: la differenza di **Battle
Rating** tra la tua linea e la squadra nemica, la composizione delle squadre,
il tasso di vittoria, l'attesa in coda, le mappe e le modalità giocate…

## Funzionalità

- Scansione della cartella dei replay (predefinita `Documents\My Games\WarThunder\Replays`)
- Lettura dei replay client: mappa, modalità (AB/RB/SB), tipo di battaglia,
  data, giocatori, squadre, linee, kill/punti, esito della partita
- Statistiche di matchmaking:
  - differenza di BR (nemici medi − il tuo BR, e BR max nemico)
  - istogrammi (differenza di BR, BR nemico medio)
  - tasso di vittoria, dimensioni delle squadre, attesa media in coda
  - tasso di vittoria per divario di BR (a fasce: downtier forte → uptier
    forte), con il K/D del giocatore locale per fascia
  - posto del giocatore locale nella sua squadra per punteggio (medio e
    «top %», colonna «Mio posto» nella tabella delle partite)
  - mappe ordinate con tasso di vittoria colorato (rosso < 30%, verde > 70%)
  - tasso di vittoria per ora (locale) e per giorno della settimana
  - serie di vittorie/sconfitte (la più lunga e quella attuale)
  - punteggio del giocatore locale rapportato alla durata della partita (punti/min)
  - statistiche del giocatore locale per nazione e classe di veicolo
  - numero medio di nemici sopra il tuo BR per partita
  - statistiche per mappa e per modalità
  - rilevamento dei veicoli assenti dal database BR (card + tooltip)
  - statistiche del giocatore locale: kill, morti, assist, punteggio medio,
    rapporto K/D (cumulati e per partita, colonna «Mio K/D» nella tabella)
  - squadriglie: partite in squadriglia, tasso di vittoria in squadriglia vs
    da solo (colonne «Squadriglia» nella tabella dei giocatori)
  - equilibrio delle squadre: differenza media di BR tra squadra 1 e squadra 2
    (istogramma + contatore di partite sbilanciate ≥ 1.0)
  - evoluzione cumulata di kill/morti nel tempo (grafico a linea)
  - migliori giocatori (kill totali, tutti i replay) ed efficacia per veicolo
  - rapporto K/D per mappa
- Tabella delle partite + dettaglio completo di una partita (giocatori, veicoli, BR)
- Verifica di nuove versioni all'avvio (interroga i tag GitHub, nessun dato inviato)
- Cronologia persistente delle partite del giocatore locale (file
  `%APPDATA%\WtReplayStats\history.json`), unita automaticamente a ogni
  analisi — pulsante «Cancella cronologia» disponibile
- Fonte e filtri: commutazione «Cartella analizzata» / «Cronologia completa»,
  filtri per periodo (predefiniti: ultimi 7/30 giorni, questo mese, mese
  scorso — o date personalizzate), modalità e mappa, applicati alle
  statistiche e alla tabella
- Esportazione CSV
- Database integrato veicolo → BR (estratto dal datamine, aggiornabile con un
  file `brdb.json` in `%LOCALAPPDATA%\WtReplayStats`)
- Pulsante «Aggiorna database BR» (scheda Informazioni): scarica il `wpcost`
  del datamine e rigenera il database se il gioco ha cambiato i BR
- Interfaccia disponibile in **francese, inglese, spagnolo, tedesco,
  italiano e russo** (lingua di sistema rilevata al primo avvio)

## Uso

1. Avvia `WtReplayStats.exe`
2. Verifica la cartella dei replay (precompilata), premi **Analizza**
3. Consulta le schede **Riepilogo**, **Partite** e **Dettagli partita**

## Download

Una versione compilata è pubblicata sul ramo `dist`:

- [WtReplayStats-win-x64.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64.zip) —
  autonoma (~61 MB, nessun .NET da installare)
- [WtReplayStats-win-x64-light.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64-light.zip) —
  leggera (richiede il runtime .NET 8 Desktop)

Le versioni sono pubblicate anche nella
[pagina delle release](https://github.com/pixtolero/wt-replays-stats/releases).

## Compilazione

```
dotnet build
dotnet test
dotnet publish src/WtReplayStats/WtReplayStats.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

La CI GitHub Actions compila, testa e pubblica un `.exe` autonomo (artefatto
`WtReplayStats-win-x64`) a ogni push su `main`.

## Come funziona

I replay client `.wrpl` contengono, dopo un'intestazione fissa, un blocco
missione BLK e un blocco risultati BLK (formato binario «FAT») con la sezione
`uiScriptsData/playersInfo`: ogni giocatore vi compare con la sua squadra, la
sua nazione e la sua linea. Ogni giocatore ha inoltre un rango economico della linea (`mrank`), quello usato dal matchmaking per
la modalità giocata: il **BR della linea** è `mrank / 3 + 1` (arrotondato a 0,1). Questo rango è la
media arrotondata dei due migliori veicoli della linea, non il loro massimo, e ogni veicolo ha anche
il proprio `mrank`. Il database `brdb.json` (formula `economicRank / 3 + 1` dal file `wpcost` del
gioco, allineato alla versione **2.63.0.5** del datamine) serve ormai solo come fallback per i vecchi
replay senza `mrank`.

### Leggere le differenze di BR

I BR individuali seguono la griglia del gioco (decimali `.0`, `.3`, `.7`).
Le **differenze mostrate sono però medie** — ad esempio la media dei BR di linea
dei ~16 nemici meno il tuo BR — quindi possono assumere valori intermedi
(+1.1, −0.6…) che non cadono sulla griglia. Colori: **verde** = downtier
(nemici più deboli in media), **rosso** = uptier, grigio = equilibrato (±0.05).

## Limiti

- I replay server (senza blocco risultati) contano solo nel totale.
- Il «risultato» (vittoria/sconfitta) corrisponde al giocatore che ha
  registrato il replay.
- I BR cambiano a ogni patch: usa il pulsante «Aggiorna database BR»
  (scheda Informazioni) per ricaricare il database dal datamine.

## Avviso e privacy

- Progetto non ufficiale: non è affiliato a Gaijin Entertainment né approvato da essa.
  *War Thunder* è un marchio di Gaijin Entertainment.
- L'applicazione si limita a **leggere** i tuoi file di replay locali: non modifica il gioco e non si
  inietta nel suo processo. Consulta i termini di utilizzo di Gaijin Entertainment: l'uso di questo
  strumento resta sotto la tua responsabilità.
- Tutto viene elaborato in locale. Le uniche richieste di rete vanno a GitHub (controllo della nuova
  versione, aggiornamento del database BR).
- I nickname degli altri giocatori sono mostrati durante l'analisi ma **mai salvati**: `history.json`
  contiene solo le tue statistiche.

## Licenze

- Codice: MIT (vedi `LICENSE`)
- Replay di esempio (test): provenienti da
  [wt_replay_decoder](https://github.com/llama-for3ver/wt_replay_decoder)
- Dati BR: estratti dai file di gioco tramite il datamine pubblico di
  [gszabi99](https://github.com/gszabi99/War-Thunder-Datamine)
