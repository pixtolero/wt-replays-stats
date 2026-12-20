# WT Replays Stats

[English](README.md) | [Français](README.fr.md) | **Deutsch** | [Español](README.es.md) | [Italiano](README.it.md) | [Русский](README.ru.md)

Eine Windows-Anwendung (WPF, .NET 8), die Ihre War-Thunder-Replays (`.wrpl`)
analysiert und **Matchmaking-Statistiken** erstellt: BR-Differenz zwischen
Ihrer Aufstellung und dem Gegnerteam, Teamzusammensetzung, Siegquote,
Wartezeit, Karten und Moden…

## Funktionen

- Scan des Replay-Ordners (Standard `Documents\My Games\WarThunder\Replays`)
- Parsen der Client-Replays: Karte, Modus (AB/RB/SB), Gefechtsart, Datum,
  Spieler, Teams, Aufstellungen, Kills/Score, Gefechtsausgang
- Matchmaking-Statistiken:
  - BR-Differenz (Ø Gegner − Ihr BR, und max. Gegner-BR)
  - Histogramme (BR-Differenz, Ø Gegner-BR)
  - Siegquote, Teamgrößen, Ø Wartezeit
  - Siegquote nach BR-Abstand (in Stufen: starkes Downtier → starkes Uptier),
    mit der K/D des lokalen Spielers pro Stufe
  - Rang des lokalen Spielers im Team nach Score (Ø und „Top-%“, Spalte
    „Mein Rang“ in der Gefechtstabelle)
  - Karten sortiert mit farbiger Siegquote (rot < 30 %, grün > 70 %)
  - Siegquote nach Uhrzeit (Ortszeit) und Wochentag
  - Siege-/Niederlagenserien (längste und aktuelle)
  - Score des lokalen Spielers relativ zur Gefechtsdauer (Score/Min.)
  - Statistiken des lokalen Spielers nach Nation und Fahrzeugklasse
  - Durchschnittliche Anzahl Gegner über Ihrem BR pro Gefecht
  - Statistiken pro Karte und Modus
  - Erkennung von Fahrzeugen ohne BR in der Datenbank (Karte + Tooltip)
  - Statistiken des lokalen Spielers: Kills, Tode, Assists, Ø Score, K/D-Quote
    (kumuliert und pro Gefecht, Spalte „Meine K/D“ in der Gefechtstabelle)
  - Squads: Gefechte im Squad, Siegquote Squad gegen Solo
    (Spalten „Squad“ in der Spielertabelle)
  - Team-Ausgeglichenheit: Ø BR-Abstand zwischen Team 1 und Team 2
    (Histogramm + Zähler ungleicher Gefechte ≥ 1.0)
  - Kumulierte Kills/Tode im Zeitverlauf (Kurve)
  - Top-Spieler (Kills gesamt, alle Replays) und Effektivität pro Fahrzeug
  - K/D-Quote pro Karte
- Gefechtstabelle + vollständige Details eines Gefechts (Spieler, Fahrzeuge, BR)
- Update-Prüfung beim Start (fragt GitHub-Tags ab, es werden keine Daten gesendet)
- Persistenter Verlauf der Gefechte des lokalen Spielers (Datei
  `%APPDATA%\WtReplayStats\history.json`), bei jeder Analyse automatisch
  zusammengeführt — Button „Verlauf löschen“ verfügbar
- Quelle und Filter: Umschaltung „Analysierter Ordner“ / „Gesamter Verlauf“,
  Filter nach Zeitraum (Vorlagen: letzte 7/30 Tage, dieser Monat, letzter
  Monat — oder eigene Daten), Modus und Karte, angewendet auf Statistiken
  und Tabelle
- CSV-Export
- Integrierte Fahrzeug→BR-Datenbank (aus dem Datamine extrahiert, Updates
  über eine Datei `brdb.json` in `%LOCALAPPDATA%\WtReplayStats` möglich)
- Button „BR-Datenbank aktualisieren“ (Tab Über): lädt den `wpcost` des
  Datamine herunter und baut die Datenbank neu, wenn das Spiel die BRs geändert hat
- Oberfläche verfügbar in **Französisch, Englisch, Spanisch, Deutsch,
  Italienisch und Russisch** (Systemsprache wird beim ersten Start erkannt)

## Verwendung

1. `WtReplayStats.exe` starten
2. Replay-Ordner prüfen (vorausgefüllt), auf **Analysieren** klicken
3. Tabs **Übersicht**, **Gefechte** und **Gefechtsdetails** ansehen

## Download

Eine kompilierte Version wird auf dem Zweig `dist` veröffentlicht:

- [WtReplayStats-win-x64.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64.zip) —
  eigenständig (~61 MB, kein .NET nötig)
- [WtReplayStats-win-x64-light.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64-light.zip) —
  leicht (benötigt die .NET-8-Desktop-Runtime)

Versionen erscheinen außerdem auf der
[Releases-Seite](https://github.com/pixtolero/wt-replays-stats/releases).

## Kompilieren

```
dotnet build
dotnet test
dotnet publish src/WtReplayStats/WtReplayStats.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Die GitHub-Actions-CI kompiliert, testet und veröffentlicht bei jedem Push
auf `main` eine eigenständige `.exe` (Artefakt `WtReplayStats-win-x64`).

## Wie es funktioniert

Client-`.wrpl`-Replays enthalten nach einem festen Header einen BLK-Missionsblock
und einen BLK-Ergebnisblock (binäres „FAT“-Format) mit dem Abschnitt
`uiScriptsData/playersInfo`: jeder Spieler erscheint dort mit Team, Land und
Aufstellung. Jeder Spieler hat dort außerdem einen wirtschaftlichen Rang der Aufstellung (`mrank`), den das
Matchmaking für den gespielten Modus verwendet: Der **Aufstellungs-BR** ist `mrank / 3 + 1` (auf 0,1
gerundet). Dieser Rang ist der gerundete Durchschnitt der beiden besten Fahrzeuge der Aufstellung,
nicht deren Maximum; jedes Fahrzeug trägt außerdem seinen eigenen `mrank`. Die Datenbank `brdb.json`
(Formel `economicRank / 3 + 1` aus der `wpcost`-Datei des Spiels, abgestimmt auf Version **2.63.0.5**
des Datamine) dient nur noch als Rückgriff für ältere Replays ohne `mrank`.

### Die BR-Differenzen lesen

Einzelne BRs folgen dem Raster des Spiels (Dezimalstellen `.0`, `.3`, `.7`).
Die **angezeigten Differenzen sind jedoch Durchschnittswerte** — z. B. der
Durchschnitt der Aufstellungs-BRs der ~16 Gegner minus Ihr BR — sie können daher
Zwischenwerte annehmen (+1.1, −0.6…), die nicht auf dem Raster liegen.
Farben: **grün** = Downtier (Gegner im Schnitt schwächer), **rot** = Uptier,
grau = ausgeglichen (±0.05).

## Grenzen

- Server-Replays (ohne Ergebnisblock) zählen nur zur Gesamtzahl.
- Das „Ergebnis“ (Sieg/Niederlage) bezieht sich auf den Spieler, der das
  Replay aufgenommen hat.
- BRs ändern sich mit jedem Patch: nutzen Sie den Button „BR-Datenbank
  aktualisieren“ (Tab Über), um die Datenbank aus dem Datamine neu zu laden.

## Hinweis und Datenschutz

- Inoffizielles Projekt: Es ist weder mit Gaijin Entertainment verbunden noch von dieser unterstützt.
  *War Thunder* ist eine Marke von Gaijin Entertainment.
- Die Anwendung **liest** nur Ihre lokalen Replay-Dateien: Sie verändert das Spiel nicht und greift
  nicht in dessen Prozess ein. Prüfen Sie die Nutzungsbedingungen von Gaijin Entertainment: Die Nutzung
  dieses Werkzeugs erfolgt auf eigene Verantwortung.
- Alles wird lokal verarbeitet. Die einzigen Netzwerkanfragen gehen an GitHub (Prüfung auf neue
  Version, Aktualisierung der BR-Datenbank).
- Die Spitznamen anderer Spieler werden während der Analyse angezeigt, aber **nie gespeichert**:
  `history.json` enthält nur Ihre eigenen Statistiken.

## Lizenzen

- Code: MIT (siehe `LICENSE`)
- Beispiel-Replays (Tests): aus
  [wt_replay_decoder](https://github.com/llama-for3ver/wt_replay_decoder)
- BR-Daten: aus den Spieldateien über das öffentliche Datamine von
  [gszabi99](https://github.com/gszabi99/War-Thunder-Datamine) extrahiert
