# Mod Translation Tool

*Türkçe: [README.tr.md](README.tr.md)*

A Windows tool that translates the language files of Minecraft mod packs (Prism Launcher instances) from **English** into one of **82 target languages** with the help of an AI model, keeps every translation in a reusable **catalog**, and installs the result as a resource pack. The user interface is English by default (Türkçe selectable). Version 1.0.0.

> **Machine translation notice.** Everything this tool produces is machine translation that nobody has reviewed. Quality depends on the model and the language (see the tiers below). Expect mistakes, review the result (the **Audit** step helps) and do not present it as human-translated work.

## What it does

1. **Scan & match** – reads the mods folder (jars, loose lang files, FTB Quests, Patchouli, KubeJS scripts) and compares it with the catalog: *Ready / Partial / New / In jar*.
2. **Auto-translate** – sends the missing lines to Ollama (local) or any OpenAI-compatible endpoint, validates placeholders and the glossary, and writes accepted lines to the catalog. It resumes where it stopped.
3. **Audit** – finds suspicious lines (broken placeholders, untranslated text, glossary violations, overflow estimates).
4. **Install to instance** – builds a resource pack, copies it to the instance and sets `lang:` in `options.txt` (a backup `options.txt.bak` is kept).

Other actions: resource pack export, missing-line export / translation import (for chat-based translation), preview & edit, catalog management, readiness report, extra-content files (FTB Quests, Patchouli, KubeJS).

## Installation

No installer. Unzip the package and run `ModTranslationTool.exe` (self-contained, .NET is included; Windows 10/11 x64). The `Light\` folder holds a 0.6 MB build that needs the .NET 8 Windows Desktop Runtime (see `Light\README-LIGHT.txt`). By default the folder next to the exe is also the **catalog folder**; pick another one in the window if you prefer. Settings are stored in `%APPDATA%\ModTranslationTool\ayar.json` (settings from the older `%APPDATA%\TurkceCeviriAraci` folder are copied once on first start; the old folder is left alone).

## Quick start

1. Pick your **Prism instance** (or choose the mods folder by hand) and the **catalog folder**.
2. Choose the **Minecraft version** and the **Target language**. The *UI language* box (top right) switches the interface between English and Türkçe; the interface always starts in English (Windows language is not followed); your choice is remembered.
3. Press **1 Scan & match**, then **2 Auto-translate…** (see Ollama below), then **3 Audit**, then **4 Install to instance**.
4. Start the game; the pack is enabled and the game language is switched automatically (untick the option to leave the language alone).

## Ollama (local, free, recommended)

1. Install Ollama from <https://ollama.com>.
2. Pull a model (12 GB GPU example): `ollama pull gemma3:12b` (alternative: `ollama pull qwen2.5:14b`). Ollama then listens on `http://localhost:11434`.
3. Run a **quality trial first** – it translates the first 100 missing lines but does *not* touch the catalog; results go to `ceviri-deneme.tsv`:

```powershell
.\ModTranslationTool.exe auto "C:\path\to\instances\X\minecraft\mods" "C:\path\to\catalog" --engine=ollama --model=gemma3:12b --lang=de_de --dry-run=100
```

4. Happy with it? Run without `--dry-run`:

```powershell
.\ModTranslationTool.exe auto "C:\path\to\mods" "C:\path\to\catalog" --engine=ollama --model=gemma3:12b --lang=de_de --batch=40 --mc=1.20.1
```

Options: `--batch=N` (batch size, default 40; use 20 if the model gets confused), `--max=N`, `--ns=a,b` (only these namespaces), `--url=...`, `--api-key=...` (or env `CEVIRI_ANAHTAR`), `--mc=...`. Flow: scan → apply shared-text suggestions → split missing lines by priority → translate → validate → write to the catalog. Rejected lines get one retry with a stricter prompt, otherwise they are skipped and listed. Exit codes: `0` ok, `3` engine/connection error (rerun the same command), `130` cancelled.

**OpenAI-compatible cloud endpoints** (secondary option; mod text is sent to that provider, check its quotas and terms): `--engine=openai --url=<base URL> --model=<model> --api-key=<key>`.

| Provider | `--url` | Model example |
|---|---|---|
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai` | `gemini-2.0-flash` |
| Groq | `https://api.groq.com/openai/v1` | `llama-3.3-70b-versatile` |
| OpenRouter | `https://openrouter.ai/api/v1` | a `:free` model |

In the GUI the same job is **Auto-translate…**; the API key is stored encrypted with Windows DPAPI (current user only).

## Supported languages and quality tiers

`ModTranslationTool.exe languages` prints the full list. The tier describes how good machine translation usually is for that language; it never blocks a language.

| Tier | Languages |
|---|---|
| **High** (16) | de_de, fr_fr, es_es, es_mx, it_it, pt_br, pt_pt, ru_ru, pl_pl, nl_nl, ja_jp, ko_kr, zh_cn, zh_tw, tr_tr, uk_ua |
| **Medium** (15) | sv_se, cs_cz, hu_hu, ro_ro, fi_fi, da_dk, nb_no, el_gr, bg_bg, id_id, th_th, vi_vn, ar_sa, he_il, hi_in |
| **Low / experimental** (51) | the other languages Minecraft ships (af_za, ca_es, hr_hr, sk_sk, … fa_ir, …). Expect many mistakes; review carefully. |

Right-to-left languages (ar_sa, he_il, fa_ir) and CJK languages get extra prompt notes; the validator ignores direction marks (U+200E/U+200F). A code that Minecraft does not know (but that looks like `xx_yy`) is accepted with a warning.

## Choosing the target language

* GUI: **Target language** list (stored in the settings).
* CLI: `--lang=<code>`, e.g. `--lang=ja_jp`. Default is `tr_tr`.
* Each language has its own data, so languages never mix:

| | `tr_tr` (backward compatible) | any other code, e.g. `de_de` |
|---|---|---|
| Catalog folder | `store\` | `store-de_de\` |
| Glossary | `sozluk.md` | `sozluk.de_de.md` (auto-created on first use) |
| Optional style note | `uslup.tr_tr.txt` | `uslup.de_de.txt` |
| Resource pack name | `Mod-Translation-tr_tr-*.zip` | `Mod-Translation-de_de-*.zip` |
| Pack description | `Türkçe çeviri` | `Machine translation (German) – not reviewed by humans` |

* **Glossary**: for languages other than Turkish the file is created the first time you need it: a header, rules, and the *protected names* (Wither, Creeper, Enderman, Blaze, Ghast, Piglin and every "çevrilmez" row of `sozluk.md`) as `English | same English` rows. Add your own `| English | Translation |` rows; the tool enforces them during auto-translation and the audit.
* **Style note** (optional): put one or two sentences in `uslup.<code>.txt` (for example: *use the informal "du", short neutral address*). It is added to the prompt. Turkish gets its built-in rule (neutral/imperative mood, no "sen").
* `--kalite-etiketi` makes `tr_tr` packs also carry the English quality label.

## Command line

```powershell
.\ModTranslationTool.exe scan      <mods> <catalog>                      # scan & status table      (--lang= --mc=)
.\ModTranslationTool.exe pack   <mods> <catalog> out.zip --lang=fr_fr --mc=1.21.1
.\ModTranslationTool.exe audit   <mods> <catalog> report.csv --lang=fr_fr
.\ModTranslationTool.exe install       <catalog> "Instance name" --lang=fr_fr
.\ModTranslationTool.exe chunk     <mods> <catalog> 60 chunk.txt --lang=es_es   # chunk for chat-based translation
.\ModTranslationTool.exe reply     <mods> <catalog> 60 reply.txt --lang=es_es   # import the reply
.\ModTranslationTool.exe missing     <mods> <catalog> out_dir   # export missing lines  (ice = import translated folder)
.\ModTranslationTool.exe languages                               # list languages and tiers
```

Add `--ui=en|tr` to choose the language of the messages. Run `ModTranslationTool.exe --help` for every command. The English names are primary; the old Turkish names still work as aliases:

| English | Turkish alias | English | Turkish alias |
|---|---|---|---|
| `scan` | `tara` | `uninstall` | `kaldir` |
| `chunk` | `parca` | `quests` | `gorev` |
| `reply` | `yanit` | `samples` | `ornekler` |
| `pairs` | `cift` | `missing` | `eksik` |
| `edit` | `duzenle` | `import` | `ice` |
| `edit-bulk` | `duzenle-toplu` | `auto` | `otomatik` |
| `delete-translations` | `ceviri-sil` | `cat-list` | `kat-liste` |
| `audit` | `denetle` | `cat-backup` | `kat-yedek` |
| `pack` | `paketle` | `cat-restore` | `kat-geri` |
| `suggest` | `oneri` | `share-export` | `paylasim-disa-aktar` |
| `inconsistent` | `tutarsiz` | `share-import` | `paylasim-ice-aktar` |
| `report` | `rapor` | `license-update` | `lisans-guncelle` |
| `install` | `kur` | `languages` | `diller` |

Flag aliases: `--lang`=`--dil`, `--ui`=`--arayuz`, `--dry-run`=`--deneme`, `--batch`=`--parti`, `--engine`=`--motor`, `--api-key`=`--anahtar`, `--apply`=`--uygula`, `--license`=`--lisans`, `--machine`=`--makine`, `--overwrite`=`--uzerine-yaz`.

Interface languages: English and Türkçe. Adding another is one new class implementing `IYerelSozluk` (copy `YerelEn.cs`); missing keys fall back to English.

## Sharing catalog (hash-only)

The tool can export a catalog that contains **no English text**, only hashes plus translations, and import one by matching
against your own mod jars (`share-export`, `share-import`, `license-update`; GUI: Other actions → Sharing catalog…).
Only permissive mod licenses are exported by default. See [Docs/CATALOG.md](Docs/CATALOG.md) (not legal advice: check the mod licenses yourself).

## Other documents

* [Docs/AUTO-TRANSLATE.md](Docs/AUTO-TRANSLATE.md) – automatic translation in detail
* [Docs/SIZE-REPORT.md](Docs/SIZE-REPORT.md) – build size notes

## Build from source

`dotnet build Source\ModTranslationTool.csproj -c Release`, `dotnet test Tests\ModTranslationTool.Tests.csproj` (.NET 8 SDK or newer, Windows).

## License

Released under the MIT License (see [LICENSE.txt](LICENSE.txt)). The translation catalog data is a separate matter and is not covered by this license. Third-party licenses (Microsoft .NET runtime bundled in the self-contained build): [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Limitations

* Machine translation, not reviewed by humans; low-tier languages are experimental.
* Source language is always English (`en_us`). Only lang/json/SNBT/Patchouli/script text is handled; baked-in images, textures and hard-coded strings are not.
* Layout: translations may be longer than the English text (audit estimates this for Latin scripts only).
* The model sees the mod text; cloud engines send it off your machine.
* `pack_format` values are known up to Minecraft 26.3; newer versions need a manual check.
* Windows only. Close the game before installing to an instance.
