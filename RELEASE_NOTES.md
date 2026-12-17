# Notes de version / Release notes

Chaque section `## vX.Y.Z` est utilisée telle quelle comme annonce de la release
GitHub correspondante (le workflow `release.yml` extrait la section du tag poussé).

## v1.7.0 — Interface multilingue (FR/EN/ES/DE/IT/RU)

### Nouveautés
- **Application disponible en 6 langues** : français, anglais, espagnol, allemand, italien, russe
- Sélecteur de langue dans l'onglet **À propos** — langue du système détectée automatiquement au premier lancement, choix conservé
- Toute l'interface est traduite : cartes de statistiques, onglets, filtres, colonnes des grilles, détails d'un match, infobulles, export CSV, messages, jours, nations, classes et tranches de BR
- L'historique existant reste compatible : les libellés stockés sont traduits à l'affichage

### What's new
- **The app is now available in 6 languages**: French, English, Spanish, German, Italian, Russian
- Language selector in the **About** tab — system language auto-detected on first launch, choice persisted
- Fully localized UI: stat cards, tabs, filters, grid columns, match details, tooltips, CSV export, messages, days, nations, classes and BR buckets
- Existing history stays compatible

### Fichiers / Files
| Fichier | Description |
|---|---|
| `WtReplayStats-win-x64.zip` | Autonome (~61 Mo) — aucun .NET à installer / self-contained, no .NET needed |
| `WtReplayStats-win-x64-light.zip` | Léger — nécessite le runtime .NET 8 Desktop / requires the .NET 8 Desktop runtime |

### Installation
1. Téléchargez et dézippez l'archive / Download and extract the archive
2. Lancez `WtReplayStats.exe`
3. Vérifiez le dossier de replays (pré-rempli), cliquez **Analyser**

Les replays sont lus en local, rien n'est envoyé en ligne. Base des Battle Ratings
embarquée (datamine gszabi99), mise à jour en un clic depuis l'onglet À propos.

Replays are read locally, nothing is uploaded. The Battle Rating database is built in
(datamine by gszabi99) and can be refreshed with one click from the About tab.
