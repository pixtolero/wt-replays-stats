# Changelog

Toutes les évolutions notables de WT Replay Stats.
Les versions suivent les tags du dépôt. Les changements de la section « Non publié » sont dans la branche `feat/mrank-lineup-br`.

## Non publié

### Calcul du BR
- Le BR de la composition d'un joueur est maintenant lu directement dans le replay (`mrank`, BR = mrank / 3 + 1) au lieu d'être déduit du meilleur véhicule de la base `brdb.json`.
  - Vérifié sur 2 replays arcade (40 joueurs) et sur les 2 replays RB de test : `mrank` du joueur = moyenne arrondie des 2 meilleurs véhicules, pas le maximum.
  - Le calcul par véhicule (max de la base) reste en repli quand le replay n'a pas de `mrank`.
  - `brdb.json` n'est plus qu'un repli.
- Le BR de chaque véhicule est lu depuis son propre `mrank` (mode-spécifique), ce qui couvre aussi les véhicules absents de la base.
- Correction : le type de véhicule (`crafts_info`) n'était jamais renseigné sur les vrais replays (comparaison du nom de bloc `array0` au lieu du champ `name`). Les statistiques par classe n'affichaient donc que « ? ».
- `PrettifyCraftType` reconnaît les vrais types du jeu : `tank`, `heavy_tank`, `tank_destroyer`, `SPAA` (Chars), `fighter`, `bomber`, `assault` (Avions).

### Historique
- Nouveau champ `BrMethod` : un match déjà enregistré avec l'ancien calcul est remplacé lors d'une nouvelle analyse du replay, sans être compté comme « ajouté ». Les anciennes valeurs restent tant que le replay n'est pas ré-analysé.
- Sauvegarde quotidienne de `history.json` (`history.json.daily-AAAAMMJJ`), une par jour, 7 conservées.

### Graphiques
- Vue « Historique » : trois courbes d'évolution glissantes sur les 20 derniers matchs (taux de victoire, K/D, écart de BR moyen), tracées à partir de 5 matchs. La valeur la plus récente est affichée en bas à droite de chaque courbe.
- Deux courbes supplémentaires : mon BR et le BR moyen ennemi match par match, et le nombre de matchs par jour (60 derniers jours, jours vides inclus).
- Le graphique de courbes gère maintenant des bornes d'axe fixes, des valeurs négatives (avec une ligne de zéro) et un format de graduation personnalisé.

### Documentation
- Les 6 README (fr, en, de, es, it, ru) expliquent le calcul par `mrank` et le terme « BR de composition » remplace « BR max des ennemis ».
- Nouvelle section « Avertissement et confidentialité » : projet non officiel, non affilié à Gaijin Entertainment, lecture de fichiers locaux uniquement, pseudos des autres joueurs affichés mais jamais enregistrés.

### Tests
- Échelle mrank → BR, priorité du `mrank` sur les véhicules, repli sans `mrank`, BR d'équipe, `mrank` de tous les joueurs des deux replays de test, type et rang des véhicules, upgrade de l'historique, sauvegardes quotidiennes.

## 1.7.3

### Parseur
- Le type de session est lu à l'offset `0x2D8` (728) et non `0x2D4` (724), qui vaut toujours 0. La valeur `0x20` correspond à une bataille aléatoire. Test de non-régression sur les deux replays de test.

## 1.7.2

### Historique
- Écriture atomique de `history.json` (fichier temporaire puis remplacement) pour éviter toute corruption en cas d'interruption.
- Un `history.json` illisible est sauvegardé en `.corrupt-<horodatage>` au lieu d'être écrasé.
- Fusion sûre : le fichier est relu juste avant l'écriture et les doublons sont ignorés, ce qui évite de perdre des matchs avec plusieurs instances.
- Déduplication par heure de début de bataille (`t|<ticks>`), avec repli sur nom de fichier, taille et date quand l'heure est absente ou invalide. Un même match renommé ou déplacé n'est plus compté deux fois.

### Base de BR
- Garde-fou : une base externe vide ou de taille douteuse (moins de la moitié de la base embarquée) est rejetée, et l'application retombe sur la base embarquée.
- La mise à jour de la base est écrite de façon atomique et refuse une base implausible.

### Documentation
- Les 6 README et les textes « à propos » localisés indiquent le bon dossier de données : `%LOCALAPPDATA%\WtReplayStats`.

## 1.7.1

### Fiabilité et sécurité
- Lecteur BLK renforcé contre les fichiers malformés : limites de taille et de profondeur, détection des cycles, positions précalculées.
- K/D : un joueur sans mort ne produit plus d'infini, la valeur est considérée comme absente.
- La base `brdb.json` mise à jour est stockée dans `%LOCALAPPDATA%\WtReplayStats` et plus à côté de l'exécutable.
- CI : permissions `contents: read` par défaut, jeton d'écriture limité au job de publication.
- Tests de non-régression pour le lecteur BLK et le K/D à zéro mort.

## 1.7.0 et antérieures

Voir les tags `v1.3.0` à `v1.7.0` du dépôt.
