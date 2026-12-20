# WT Replays Stats

**English** | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md) | [Italiano](README.it.md) | [Русский](README.ru.md)

A Windows application (WPF, .NET 8) that analyzes your War Thunder replays
(`.wrpl`) and produces **matchmaking statistics**: the **Battle Rating**
difference between your lineup and the enemy team, team composition,
win rate, queue wait time, maps and modes played…

## Features

- Scan of the replays folder (default `Documents\My Games\WarThunder\Replays`)
- Client replay parsing: map, mode (AB/RB/SB), battle type, date, players,
  teams, lineups, kills/scores, match outcome
- Matchmaking statistics:
  - BR difference (average enemies − your BR, and max enemy BR)
  - histograms (BR difference, average enemy BR)
  - win rate, team sizes, average queue wait time
  - win rate by BR gap (in buckets: big downtier → big uptier), with the
    local player's K/D per bucket
  - local player's rank in their team by score (average and "top %",
    "My rank" column in the match table)
  - maps sorted with colored win rate (red < 30%, green > 70%)
  - win rate by hour (local time) and by day of the week
  - win/loss streaks (longest and current)
  - local player's score relative to match duration (score/min)
  - local player's stats by nation and by vehicle class
  - average number of enemies above your BR per match
  - statistics per map and per mode
  - detection of vehicles missing from the BR database (card + tooltip)
  - local player's stats: kills, deaths, assists, average score, K/D ratio
    (cumulated and per match, "My K/D" column in the match table)
  - squads: matches played in a squad, squad vs solo win rate
    ("Squad" columns in the player table)
  - team balance: average BR gap between team 1 and team 2
    (histogram + counter of unbalanced matches ≥ 1.0)
  - cumulative kills/deaths over time (line chart)
  - top players (total kills, all replays) and per-vehicle effectiveness
  - K/D ratio per map
- Match table + full detail of a match (players, vehicles, BR)
- New-version check at startup (queries GitHub tags, no data sent)
- Persistent match history for the local player (file
  `%APPDATA%\WtReplayStats\history.json`), merged automatically on every
  analysis — a "Clear history" button is available
- Source and filters: "Analyzed folder" / "Full history" switch, filters by
  period (presets: last 7/30 days, this month, last month — or custom dates),
  mode and map, applied to the statistics and the grid
- CSV export
- Built-in vehicle → BR database (extracted from the datamine, can be
  updated via a `brdb.json` file in `%LOCALAPPDATA%\WtReplayStats`)
- "Update BR database" button (About tab): downloads the datamine `wpcost`
  and rebuilds the database if the game changed the BRs
- Interface available in **French, English, Spanish, German, Italian and
  Russian** (system language auto-detected on first launch)

## Usage

1. Run `WtReplayStats.exe`
2. Check the replays folder (pre-filled), click **Analyse**
3. Browse the **Summary**, **Matches** and **Match details** tabs

## Download

A compiled build is published on the `dist` branch:

- [WtReplayStats-win-x64.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64.zip) —
  self-contained (~61 MB, no .NET to install)
- [WtReplayStats-win-x64-light.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64-light.zip) —
  lightweight (requires the .NET 8 Desktop runtime)

Releases are also published per version on the
[releases page](https://github.com/pixtolero/wt-replays-stats/releases).

## Building

```
dotnet build
dotnet test
dotnet publish src/WtReplayStats/WtReplayStats.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

GitHub Actions CI builds, tests and publishes a self-contained `.exe`
(`WtReplayStats-win-x64` artifact) on every push to `main`.

## How it works

Client `.wrpl` replays contain, after a fixed header, a BLK mission block and
a BLK results block ("FAT" binary format) with the
`uiScriptsData/playersInfo` section: each player appears there with their
team, country and lineup. Each player also has a lineup economic rank (`mrank`) there, the one the matchmaker uses for the
mode being played: the **lineup BR** is `mrank / 3 + 1` (rounded to 0.1). This rank is the rounded
average of the lineup's two best vehicles, not their maximum, and each vehicle carries its own
`mrank` too. The `brdb.json` database (`economicRank / 3 + 1` formula from the game's `wpcost` file,
aligned with version **2.63.0.5** of the datamine) is now only a fallback for older replays
without `mrank`.

### Reading the BR differences

Individual BRs follow the game's grid (`.0`, `.3`, `.7` decimals). However,
the **displayed differences are averages** — for instance the average of the
lineup BRs of the ~16 enemies minus your BR — so they can take intermediate
values (+1.1, −0.6…) that do not fall on the grid. Colors: **green** =
downtiered (enemies weaker on average), **red** = uptiered, gray = balanced
(±0.05).

## Limitations

- Server replays (without a results block) only count toward the total.
- The "result" (win/loss) is the one of the player who recorded the replay.
- BRs change with every patch: use the "Update BR database" button (About
  tab) to reload the database from the datamine.

## Disclaimer and privacy

- Unofficial project: it is neither affiliated with nor endorsed by Gaijin Entertainment.
  *War Thunder* is a trademark of Gaijin Entertainment.
- The application only **reads** your local replay files: it does not modify the game and does not
  inject into its process. Check Gaijin Entertainment's terms of use: using this tool remains your
  own responsibility.
- Everything is processed locally. The only network requests go to GitHub (new version check, BR
  database update).
- Other players' nicknames are shown during the analysis but **never saved**: `history.json` only
  contains your own statistics.

## License

- Code: MIT (see `LICENSE`)
- Sample replays (tests): from
  [wt_replay_decoder](https://github.com/llama-for3ver/wt_replay_decoder)
- BR data: extracted from the game files via the public datamine of
  [gszabi99](https://github.com/gszabi99/War-Thunder-Datamine)
