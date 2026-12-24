# Dieser Fork

Fork von [IAmParadox27/jellyfin-plugin-home-sections](https://github.com/IAmParadox27/jellyfin-plugin-home-sections)
mit eigenen Änderungen auf `main`. Installiert wird er über das Repository aus
[jellyfin-plugins](https://github.com/zerso0408/jellyfin-plugins).

## Änderungen vom Original holen

Auf GitHub: **Sync fork → Update branch**. Bei Konflikten, oder lokal:

```bash
git fetch upstream
git merge upstream/main
git push
```

In einem neuen Klon fehlt `upstream` noch:

```bash
git remote add upstream https://github.com/IAmParadox27/jellyfin-plugin-home-sections.git
```

## Neue Version veröffentlichen

Das Holen allein veröffentlicht nichts, solange die Version gleich bleibt. `AssemblyVersion` in
`src/Jellyfin.Plugin.HomeScreenSections/Properties/AssemblyInfo.cs` und `changelog` in
`build/meta.json` ändern und auf `main` pushen, den Rest macht GitHub Actions.

Der Fork hat dieselbe Plugin-ID wie das Original. Jellyfin nimmt aus allen eingetragenen Repositories
die höchste Version, die des Forks muss deshalb über der des Originals liegen.
