# cascctl

A cross-platform command-line tool for reading **CASC** (Content Addressable Storage Container)
format storage - the archive format used by a number of game and application installers to store
their asset data. `cascctl` can enumerate, inspect, and extract files from a local CASC storage
directory on Windows, macOS, and Linux.

It's a thin, scriptable front end over a pure-managed CASC reader - no native dependencies, no
installer, just a single executable.

## What is CASC storage?

A CASC storage is a directory (usually containing a `.build.info` file and a `Data` subfolder)
that holds content-addressed, encoded/compressed file data plus an index ("root") mapping some
form of name or ID to that data. Two broad root shapes exist:

- **Self-describing roots** embed their own name database inside the storage. `cascctl` can list
  and extract these out of the box, no extra input needed.
- **ID-indexed roots** only know files by a numeric ID; recovering human-readable paths requires
  an external *listfile* (a simple `id;path/to/file.ext` CSV, usually maintained by a storage
  format's community) passed via `--listfile`. Without one, files are still fully readable - just
  addressable only by numeric ID (`--id`), not by name.

Some storages host more than one distinct product under a single shared `Data` folder; pick which
one you want with `--product` (the available codes are listed in the storage's `.build.info`).

## Install / build

Requires the [.NET SDK](https://dotnet.microsoft.com/download) (10.0 or later) to build from
source. No SDK is needed to just run a published binary.

```sh
git clone https://github.com/tinyioda/cascctl.git
cd cascctl
./build.sh      # macOS / Linux
# or
.\build.ps1     # Windows (PowerShell)
```

This publishes self-contained, single-file binaries for `win-x64`, `osx-x64`, `osx-arm64`, and
`linux-x64` into `publish/<rid>/cascctl[.exe]`. Each one is fully standalone - no .NET runtime
needs to be installed to run it.

Or just build and run from source directly:

```sh
dotnet run --project src/cascctl -- <command> ...
```

## Commands

Every command accepts `<storage>` (the path to the CASC storage root) and, where relevant,
`--product`, `--listfile`, and `--quiet`.

### `extract` - bulk-extract files

```sh
cascctl extract <storage> <output> [options]
```

Walks the storage's file tree and writes matching files to `<output>`, preserving their original
relative paths.

| Option | Default | Meaning |
|---|---|---|
| `--mask <pattern>` | `*` | Wildcard filter (`*`, `?`) applied to each entry's full relative path. |
| `--product <code>` | *(auto-detect)* | Product code, for multi-product storage. |
| `--listfile <path>` | *(none)* | External listfile CSV, for an ID-indexed root. |
| `--on-missing <skip\|fail>` | `skip` | What to do when an entry is indexed but its data isn't actually present locally (e.g. an uninstalled optional component). `skip` logs it to `_skipped.log` and continues; `fail` counts it as an error in `_errors.log`. |
| `--existing <skip\|overwrite\|fail>` | `skip` | What to do when the destination file already exists. `skip` leaves it alone (cheap to resume an interrupted extraction); `overwrite` replaces it; `fail` counts it as an error. |
| `--dry-run` | off | Scan and report counts without writing any files. |
| `--jobs <n>` | up to 8, capped to CPU count | Number of files to extract concurrently. |
| `--progress-interval <n>` | `2000` | Print a progress line every N entries (`0` disables it). |
| `--quiet` | off | Suppress progress/info output on stderr. |

Two log files are written (appended) to `<output>`: `_skipped.log` (one path per line, entries
skipped under `--on-missing skip`) and `_errors.log` (`path<TAB>reason` per line, for real
failures, missing-data-when-`--on-missing fail`, or already-exists-when-`--existing fail`).

```sh
# Extract everything
cascctl extract /path/to/casc/storage ./out

# Extract just one subtree, overwriting anything already there, with 8 parallel workers
cascctl extract /path/to/casc/storage ./out --mask "locale/en-us/*" --existing overwrite --jobs 8

# Multi-product storage: pick a product, resolve names via an external listfile
cascctl extract /path/to/casc/storage ./out --product abcd --listfile ./listfile.csv

# See what would happen without writing anything
cascctl extract /path/to/casc/storage ./out --dry-run
```

### `list` - enumerate entries

```sh
cascctl list <storage> [options]
```

| Option | Default | Meaning |
|---|---|---|
| `--mask <pattern>` | `*` | Wildcard filter, same as `extract`. |
| `--format <text\|json>` | `text` | Output format (always written to stdout). |
| `--long` | off | Include each entry's uncompressed size (slower - requires an extra lookup per entry). |
| `--limit <n>` | *(none)* | Stop after N matching entries. |

```sh
cascctl list /path/to/casc/storage --mask "sound/*.ogg"
cascctl list /path/to/casc/storage --format json --limit 50 > sample.json
cascctl list /path/to/casc/storage --long | sort -n
```

### `info` - storage metadata

```sh
cascctl info <storage> [--product <code>] [--listfile <path>]
```

Prints the product in use, total entry counts as reported by the root, how many of those entries
currently have a resolved name/path in the tree, and whether `--listfile` is needed/was used.
Useful for a first look at an unfamiliar storage before deciding on a mask.

### `get` - extract a single file

```sh
cascctl get <storage> <output-file> [--id <n> | --hash <hex> | --name <path>]
```

Extracts exactly one file, specified by exactly one of `--id` (numeric file ID), `--hash` (content
key, as hex), or `--name` (its full path, for a storage where names are resolvable).

```sh
cascctl get /path/to/casc/storage ./out.bin --id 123456
cascctl get /path/to/casc/storage ./out.bin --name "sound/ambient/rain.ogg"
```

### `fetch` - download a listfile (or anything else)

```sh
cascctl fetch <url> -o <output-file>
```

A small convenience wrapper around a plain HTTP GET, mainly so you can pull a listfile straight
into place without reaching for a separate downloader:

```sh
cascctl fetch https://example.com/listfiles/mystorage.csv -o listfile.csv
cascctl extract /path/to/casc/storage ./out --listfile listfile.csv
```

## Notes

- All path matching and output uses the platform's native path separator; masks should be written
  accordingly (e.g. `locale\en-us\*` on Windows, `locale/en-us/*` elsewhere).
- On Windows, output paths are automatically long-path-prefixed (`\\?\`, or `\\?\UNC\` for network
  destinations), since CASC trees routinely nest deeper than the 260-character `MAX_PATH` limit.
- `extract` and `get` open each file by its own enumerated content/encoding key rather than
  re-resolving by name, so the exact entry that was found is the one that gets read back.

## Dependencies

- [CascLib](https://github.com/WoW-Tools/CascLib) (NuGet package `CascLib`, by TOM_RUS) - a pure
  managed (no native/P-Invoke) CASC storage reader, which does the actual format parsing. Consumed
  as a published NuGet package; no source from it is vendored into this repository. Its upstream
  repository does not carry an explicit license file - it's used here as-is via the public NuGet
  package it publishes.
- [System.CommandLine](https://github.com/dotnet/command-line-api) (Microsoft, MIT) - command-line
  parsing and help-text generation.

## License

MIT - see [LICENSE](LICENSE). This covers `cascctl`'s own code; see **Dependencies** above for the
libraries it uses.
