# Sharing catalog (hash-only)

> **This is not legal advice. Check the licenses of the mods before you publish or redistribute anything.**
> Nothing in this tool uploads or publishes anything; export only writes a local `.zip` file.

## Why hash-only?

The local catalog (`store\<namespace>\<jar sha1>\`) keeps the English source text next to each translation, because that is how
matching works. The English text belongs to the mod authors, and many mod licenses do not allow redistributing it.
A **sharing catalog** therefore contains **no English text at all**: for every line it stores only a short hash of the
English text plus the translation. Whoever imports it needs the mod itself: the tool hashes the English text found in the
importer's own jars and applies a translation only when the hash matches. Lines whose English text changed are skipped.

## File format

A sharing catalog is one `.zip`:

```
manifest.json
<namespace>/<jar sha1>.json      (one file per namespace and jar version)
```

`manifest.json`:

| field | meaning |
|---|---|
| `bicimSurumu` | format version (currently `1`) |
| `dil` | target language code, e.g. `tr_tr` |
| `olusturma` | creation time (UTC, ISO 8601) |
| `aracSurumu` | tool version |
| `motor` | translation engine/model description, e.g. `gemma3:12b` or `claude` (`--engine=`) |
| `makineCevirisi` | `true` if machine translated (`--machine=yes\|no`, default `evet`) |
| `toplamAdAlani`, `toplamSatir` | number of namespace files and rows |
| `dosyalar` | map `path -> SHA-256 hex` of every namespace file |

Namespace file:

```json
{
  "modid": "examplemod",
  "jarSha1": "40 hex chars",
  "mc": "1.20.1",
  "lisans": "MIT",
  "girdiler": {
    "item.examplemod.sword": { "h": "<32 hex>", "t": "translated text" }
  }
}
```

* `h` = first 16 bytes (32 hex characters) of `SHA-256(English text, UTF-8, whitespace exactly as it is)`.
* Some mods use an English sentence as the language key. Such keys (containing whitespace, or equal to the English text) are
  stored as `~<hash>` so they do not leak the text.
* `t` = the translation. **The English text is never written.** A translation may of course contain proper names that were kept in English (e.g. a mob or mod name).
* Rows whose translation is identical to the English text are not exported (they would reveal the English text and carry no
  translation information). Rows whose placeholders (`%s`, `§a`, `{0}` …) differ from the English are not exported either.

## License policy

When the tool reads a jar it records the license in the catalog entry's `meta.json` (`lisans`): `license` from
`META-INF/mods.toml` / `neoforge.mods.toml`, `fabric.mod.json`, `quilt.mod.json`, or `mcmod.info`; otherwise `bilinmiyor` (unknown).
For entries created earlier, run `lisans-guncelle <mods> <catalogRoot>` once: it scans a mods folder and adds the license to
matching entries (by jar sha1, or by mod id for older versions of the same mod).

**Default (`--lisans=izinli`)**: only known permissive licenses are exported: MIT, Apache-2.0, BSD, GPL / LGPL / AGPL variants,
MPL, CC0, CC-BY (not the -NC / -ND variants), Unlicense, ISC. `All Rights Reserved`, `bilinmiyor` and everything else is
**skipped and listed in the report** (mod name and license).

`--lisans=hepsi` exports everything. A warning is printed; you are responsible for the licenses.

## Commands

```powershell
# create the license info for entries made before this feature (read-only on the mods folders)
ModTranslationTool.exe license-update "<mods folder>" "<catalog root>"

# export (default: permissive licenses only)
ModTranslationTool.exe share-export "<catalog root>" share-tr_tr.zip [--lang=tr_tr] [--license=allowed|all] [--ns=a,b] [--engine=gemma3:12b] [--machine=yes|no]

# import: dry run first, then for real (file or https:// URL)
ModTranslationTool.exe share-import "<catalog root>" share-tr_tr.zip --mods="<mods folder>" --dry-run
ModTranslationTool.exe share-import "<catalog root>" share-tr_tr.zip --mods="<mods folder>"
```

The same functions are in the GUI: **Other actions → Sharing catalog…** (Export / Import tabs, license option, dry-run checkbox, report).

Export report: how many namespaces and rows were exported, how many namespaces were skipped (and why), how many rows were left
out because the translation equals the English text or has broken placeholders, and the zip size.

Import report: rows in the file, hash matches, added, rejected, skipped because the English text changed, not present in the file.
Without `--dil` the language in the manifest is used. Before anything is written an automatic catalog backup is taken
(`yedekler\otomatik-<lang>-*.zip`).

## Security limits

The importer treats a sharing catalog as untrusted input:

* the manifest and the SHA-256 of every file are verified first; a corrupt or modified file is refused as a whole;
* only `manifest.json` and `<namespace>/<40 hex>.json` are accepted; paths with `..`, `\`, `:` or absolute paths are refused;
* limits: 20 000 files, 64 MB per extracted file, 768 MB extracted in total, 400 MB zip/download, extraction ratio
  limit (zip bombs), 20 000 characters per text, 3 000 000 rows;
* every translation goes through the normal validator: placeholder/token mismatch, empty or garbled text, and glossary violations
  (when a glossary file exists) are rejected; nothing but the validated translation is written;
* URLs must be `https://`; the tool never connects anywhere unless you press *Import from URL*; the download is verified like a local file;
* `--dry-run` (dry run) writes nothing, not even a backup.

## Suggested community flow (a suggestion only; nothing is published by the tool)

1. Translate your pack, run `lisans-guncelle`, then export with the default permissive filter.
2. Look at the report and the skipped list; open the zip and confirm there is no English text.
3. Check the licenses of the included mods yourself; remove namespaces you are unsure about (`--ns=`).
4. Share the `.zip` where you like (for example a repository you control), together with the manifest information
   (language, engine, machine translation flag) and a note that the translations are unreviewed machine output.
5. Others import with `--dry-run` first, then for real, and report bad lines back to you.
