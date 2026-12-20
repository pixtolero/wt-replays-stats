# WT Replays Stats

[English](README.md) | **Français** | [Deutsch](README.de.md) | [Español](README.es.md) | [Italiano](README.it.md) | [Русский](README.ru.md)

Application Windows (WPF, .NET 8) qui analyse vos replays War Thunder (`.wrpl`)
et établit des **statistiques de matchmaking** : différence de **Battle Rating**
entre votre ligne de formation et l'équipe ennemie, composition des équipes,
taux de victoire, temps d'attente en file, cartes et modes joués…

## Fonctionnalités

- Scan du dossier de replays (par défaut `Documents\My Games\WarThunder\Replays`)
- Lecture des replays client : carte, mode (AB/RB/SB), type de bataille, date,
  joueurs, équipes, lignes de formation, kills/scores, issue du match
- Statistiques de matchmaking :
  - différence de BR (ennemis moyens − votre BR, et BR max ennemi)
  - histogrammes (différence de BR, BR ennemi moyen)
  - taux de victoire, taille des équipes, temps d'attente moyen
  - taux de victoire par écart de BR (par tranches : gros downtier → gros uptier),
    avec le K/D du joueur local par tranche
  - rang du joueur local dans son équipe par score (moyen et « top % », colonne
    « Mon rang » dans la table des matchs)
  - cartes triées avec taux de victoire coloré (rouge < 30 %, vert > 70 %)
  - taux de victoire par heure (locale) et par jour de la semaine
  - séries de victoires/défaites (plus longues et en cours)
  - score du joueur local rapporté à la durée du match (score/min)
  - stats du joueur local par nation et par classe de véhicule
  - nombre moyen d'ennemis au-dessus de votre BR par match
  - statistiques par carte et par mode
  - détection des véhicules absents de la base BR (carte + tooltip)
  - statistiques du joueur local : kills, morts, assists, score moyen, ratio K/D
    (cumulés et par match, colonne « Mon K/D » dans la table des matchs)
  - escouades : matchs joués en escouade, taux de victoire en escouade vs solo
    (colonnes « Escouade » dans la table des joueurs)
  - équilibrage des équipes : écart de BR moyen entre l'équipe 1 et l'équipe 2
    (histogramme + compteur de matchs déséquilibrés ≥ 1.0)
  - évolution cumulée des kills/morts dans le temps (courbe)
  - top joueurs (kills cumulés, tous replays) et efficacité par véhicule
  - ratio K/D par carte
- Table des matchs + détail complet d'un match (joueurs, véhicules, BR)
- Vérification de nouvelle version au démarrage (interroge les tags GitHub,
  aucun envoi de données)
- Historique persistant des matchs du joueur local (fichier
  `%APPDATA%\WtReplayStats\history.json`), fusionné automatiquement à chaque
  analyse — bouton « Effacer l'historique » disponible
- Source et filtres : bascule « Dossier analysé » / « Historique complet »,
  filtres par période (préréglages : 7/30 derniers jours, ce mois, le mois
  dernier — ou dates personnalisées), mode et carte, appliqués aux
  statistiques et à la grille
- Export CSV
- Base véhicules → BR intégrée (extraite du datamine, mise à jour possible via
  un fichier `brdb.json` dans `%LOCALAPPDATA%\WtReplayStats`)
- Bouton « Mettre à jour la base BR » (onglet À propos) : télécharge le
  `wpcost` du datamine et régénère la base si le jeu a changé les BR
- Interface disponible en **français, anglais, espagnol, allemand, italien et
  russe** (langue du système détectée au premier lancement)

## Utilisation

1. Lancez `WtReplayStats.exe`
2. Vérifiez le dossier de replays (pré-rempli), cliquez **Analyser**
3. Consultez les onglets **Résumé**, **Matchs** et **Détails d'un match**

## Téléchargement

Une version compilée est publiée sur la branche `dist` :

- [WtReplayStats-win-x64.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64.zip) —
  autonome (~61 Mo, aucun .NET à installer)
- [WtReplayStats-win-x64-light.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64-light.zip) —
  léger (nécessite le runtime .NET 8 Desktop)

Les versions sont également publiées sur la
[page des releases](https://github.com/pixtolero/wt-replays-stats/releases).

## Compilation

```
dotnet build
dotnet test
dotnet publish src/WtReplayStats/WtReplayStats.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

La CI GitHub Actions compile, teste et publie un `.exe` autonome (artefact
`WtReplayStats-win-x64`) à chaque push sur `main`.

## Comment ça marche

Les replays client `.wrpl` contiennent, après un en-tête fixe, un bloc mission
BLK et un bloc de résultats BLK (format binaire « FAT ») avec la section
`uiScriptsData/playersInfo` : chaque joueur y figure avec son équipe, son pays
et sa ligne de formation. Chaque joueur y a aussi un rang économique de formation (`mrank`), celui qu'utilise le matchmaking
pour le mode joué : le **BR de formation** vaut `mrank / 3 + 1` (arrondi à 0,1). Ce rang est la moyenne
arrondie des deux meilleurs véhicules de la formation, et non leur maximum ; chaque véhicule porte
aussi son propre `mrank`. La base `brdb.json` (formule `economicRank / 3 + 1` du fichier `wpcost` du
jeu, recalée sur la version **2.63.0.5** du datamine) ne sert plus que de repli pour les anciens
replays sans `mrank`.

### Lire les différences de BR

Les BR individuels suivent la grille du jeu (décimales `.0`, `.3`, `.7`).
En revanche, les **différences affichées sont des moyennes** — par exemple la
moyenne des BR de formation des ~16 ennemis moins votre BR — elles peuvent donc
prendre des valeurs intermédiaires (+1.1, −0.6…) qui ne tombent pas sur la
grille. Couleurs : **vert** = downtiered (ennemis en moyenne plus faibles),
**rouge** = uptiered, gris = équilibré (±0.05).

## Limites

- Les replays serveur (sans bloc de résultats) ne comptent que dans le total.
- Le « résultat » (victoire/défaite) correspond au joueur qui a enregistré le replay.
- Les BR évoluent à chaque patch : utilisez le bouton « Mettre à jour la base
  BR » (onglet À propos) pour recharger la base depuis le datamine.

## Avertissement et confidentialité

- Projet non officiel : il n'est ni affilié à Gaijin Entertainment ni approuvé par elle.
  *War Thunder* est une marque de Gaijin Entertainment.
- L'application se contente de **lire** vos fichiers de replay locaux : elle ne modifie pas le jeu et
  ne s'injecte pas dans son processus. Consultez les conditions d'utilisation de Gaijin
  Entertainment : l'usage de cet outil reste sous votre responsabilité.
- Tout est traité en local. Les seules requêtes réseau vont vers GitHub (vérification d'une nouvelle
  version, mise à jour de la base BR).
- Les pseudos des autres joueurs sont affichés pendant l'analyse mais **jamais enregistrés** :
  `history.json` ne contient que vos propres statistiques.

## Licences

- Code : MIT (voir `LICENSE`)
- Replays d'exemple (tests) : issus de
  [wt_replay_decoder](https://github.com/llama-for3ver/wt_replay_decoder)
- Données BR : extraites des fichiers du jeu via le datamine public de
  [gszabi99](https://github.com/gszabi99/War-Thunder-Datamine)
