# Automatic translation

The tool can have an AI model translate the missing lines itself. Placeholder validation, glossary (`sozluk.md`) and catalog writing are the same as for `reply`. It resumes where it stopped (the catalog is persistent); Ctrl+C exits cleanly. This page is the short version; the main [README.md](../README.md) has the full description.

## 1) Ollama (local, free, recommended)

1. Install Ollama for Windows from <https://ollama.com>.
2. Pull a model (12 GB GPU example): `ollama pull gemma3:12b`. Alternative: `ollama pull qwen2.5:14b` (fits in 12 GB, a bit slower). Try `gemma3:12b` first.
3. Ollama listens on `http://localhost:11434`.

## 2) Quality trial first (`--dry-run=N`)

Translates the first 100 missing lines but does **not** write to the catalog; it writes `namespace:key<TAB>English<TAB>translation` to `ceviri-deneme.tsv`:

```powershell
.\ModTranslationTool.exe auto "C:\path\to\instances\EXAMPLE\minecraft\mods" "C:\path\to\catalog" --engine=ollama --model=gemma3:12b --dry-run=100
```

Open the file (Excel/Notepad) and judge the quality. If it is good, run without `--dry-run`.

## 3) Real run

```powershell
.\ModTranslationTool.exe auto "C:\path\to\mods" "C:\path\to\catalog" --engine=ollama --model=gemma3:12b --batch=40 --mc=1.20.1
```

Options: `--batch=N` (default 40; use 20 if the model gets confused), `--max=N` (at most N lines), `--url=...`, `--api-key=...` (or env `CEVIRI_ANAHTAR`), `--mc=...`, `--lang=...`, `--ns=a,b` (only these namespaces). Flow: scan, apply shared-text suggestions, split missing lines by priority, translate, validate, write to the catalog. Rejected lines are retried once with a stricter prompt, otherwise skipped and listed at the end. Lines per minute and the remaining time are printed after each batch.

Exit codes: 0 ok, 3 engine/connection error (rerun the same command), 130 cancelled.

In the window, **Auto-translate…** does the same job. The API key is stored encrypted with Windows DPAPI, readable by the current user only.

## 4) Free cloud endpoints (OpenAI-compatible, secondary)

`--engine=openai --url=<base URL> --model=<model> --api-key=<key>`. Addresses and model names change; **check quotas and limits on the provider's site**. Mod text is sent to that provider.

| Provider | `--url` | Model example |
|---|---|---|
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai` | `gemini-2.0-flash` |
| Groq | `https://api.groq.com/openai/v1` | `llama-3.3-70b-versatile` |
| OpenRouter | `https://openrouter.ai/api/v1` | a `:free` model, e.g. `meta-llama/llama-3.3-70b-instruct:free` |

```powershell
.\ModTranslationTool.exe auto "C:\path\to\mods" "C:\path\to\catalog" --engine=openai --url=https://api.groq.com/openai/v1 --model=llama-3.3-70b-versatile --api-key=KEY --batch=20 --max=500
```

Free quotas are per minute/day; when exceeded the tool reports an error and exits, then continue with the same command. The old Turkish names (`otomatik`, `--motor`, `--parti`, `--deneme`, `--anahtar`) still work as aliases.