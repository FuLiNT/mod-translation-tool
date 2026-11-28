# Size report — Mod Translation Tool

Measured 2026-11-28 · .NET SDK 10.0.402, target net8.0-windows, win-x64.

| Experiment | Size | Result | Note / risk |
|---|---|---|---|
| Baseline (earlier release, self-contained single file, compressed) | 71.77 MB (+ 93 KB pdb) | reference | Runtime + WinForms + BCL embedded |
| DebugType=none, DebugSymbols=false, SatelliteResourceLanguages=en | 66.0 MB (−5.7 MB) | **APPLIED** | Safe. Satellite languages are WinForms resource languages; the UI languages come from the app's own dictionaries |
| + UseSystemResourceKeys | (tried together with trimming) | **NOT APPLIED** | Turns exception messages into key names; breaks user-visible error text |
| PublishTrimmed + TrimMode=partial | 43.5 MB (−22.6 MB) but **does not run** | **NOT APPLIED** | The SDK raises NETSDK1175 for WinForms; forced with `_SuppressWinFormsTrimError` the app crashes at startup with `JsonSerializerIsReflectionDisabled` (`--screenshots`). Not officially supported for WinForms; too risky |
| InvariantGlobalization | — | already on | No tr-TR culture (known behavior) |
| TieredPGO=false, TieredCompilationQuickJitForLoops | no size effect | APPLIED | Small startup benefit expected; not measured |
| **Full build** (self-contained, single file, compressed) | ≈66 MB | **APPLIED** → `Release\Full\` | About 8 % smaller than before. More is not possible without trimming (most of the size is .NET + WinForms) |
| **Light build** (framework-dependent, single file) | ≈0.66 MB | **APPLIED** → `Release\Light\` | Needs the .NET 8 Windows Desktop Runtime; if missing, Windows shows its own message with a download link. `README-LIGHT.txt` included |

## Where the size goes (full build)
Almost all of it is the embedded .NET runtime (coreclr, System.Private.CoreLib) and the WinForms/System.Drawing assemblies. Application code and icon are about 0.6 MB. The icon is generated from code (no extra asset); the .ico file is about 30 KB.

## Recommendation
Share the zip with both builds: the light one (0.66 MB, needs the runtime) and the full one (≈66 MB). Native AOT is not possible for WinForms; the light build is the most realistic way to go smaller.