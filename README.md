# cascctl

A cross-platform command-line tool for reading **CASC** (Content Addressable Storage Container)
format storage - the archive format used by a number of game and application installers to store
their asset data. `cascctl` can enumerate, inspect, and extract files from a local CASC storage
directory on Windows, macOS, and Linux, and also has its own simple pack/unpack archive format
(see [`pack`/`unpack`](#pack--unpack---cascctls-own-archive-format-not-a-real-casc-storage) below).

It's a thin, scriptable front end: all the actual CASC-reading logic (opening storage, extraction,
the pack/unpack archive format) lives in [CascKit](https://github.com/tinyioda/casckit), a
separate, CLI-agnostic class library this tool depends on. cascctl itself is just argument
parsing, console output formatting, and progress/log display over that library - no native
dependencies, no installer, just a single executable.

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

Building from source currently also requires a sibling checkout of
[CascKit](https://github.com/tinyioda/casckit) - there's no published package feed for it yet, so
cascctl's project references it by relative path. Clone both repos as siblings under the same
parent directory:

```sh
git clone https://github.com/tinyioda/casckit.git
git clone https://github.com/tinyioda/cascctl.git
cd cascctl
./build.sh      # macOS / Linux
# or
.\build.ps1     # Windows (PowerShell)
```

(Once CascKit is published as a NuGet package, this sibling-checkout step goes away.)

This publishes self-contained, single-file binaries for `win-x64`, `osx-x64`, `osx-arm64`, and
`linux-x64` into `publish/<rid>/cascctl[.exe]`. Each one is fully standalone - no .NET runtime
needs to be installed to run it.

Or just build and run from source directly:

```sh
dotnet run --project src/cascctl -- <command> ...
```

Run `cascctl --help` (or `cascctl <command> --help`, e.g. `cascctl extract --help`) at any time
for the full, always-current list of commands and options - the reference below mirrors it, but
the built-in help is generated directly from the same option definitions, so it can't drift.

### Releases

Every push to `main` (i.e. every merged PR) automatically creates a
[GitHub Release](https://github.com/tinyioda/cascctl/releases), tagged `v0.1.<N>` where `N` is
that release workflow run's auto-incrementing GitHub Actions run number - always increasing, never
reused, no manual version bumping (see [CascKit](https://github.com/tinyioda/casckit)'s README for
the same scheme there). Each release runs the full test suite, then runs `build.sh` to produce all
4 platform binaries and attaches each as a zipped release asset
(`cascctl-win-x64.zip`, `cascctl-osx-x64.zip`, `cascctl-osx-arm64.zip`, `cascctl-linux-x64.zip`) -
the same binaries `./build.sh`/`.\build.ps1` produce locally, just built and published automatically.

### Running the tests

```sh
dotnet test
```

Runs the `CascCtl.Tests` suite (xUnit) from the repo root via `cascctl.slnx`. These cover flag
parsing/defaults, the `Log`/`LogLoggerAdapter` level-filtering logic, and `pack`/`unpack` exit
codes and round-tripping - all self-contained, no real CASC storage needed. (CascKit's own test
suite, in its own repo, covers the actual CASC-reading engine the same way.)

## Commands

Every command accepts `<storage>` (the path to the CASC storage root) and, where relevant,
`--product`, `--listfile`, `--quiet`, and `--log-level` (see [Logging](#logging) below).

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
| `--progress-interval <n>` | `2000` | Print a progress line every N entries (`0` disables it); these lines are logged at `Info` level, so they're hidden at `Warning`/`Error`. |
| `--stats` | off | Add a rough running/final total size in MB alongside the file counts, in both progress lines and the final summary. Size comes for free from each file already written to disk; under `--dry-run` (where nothing is written) it costs one extra lookup per entry instead. |
| `--log-level` / `--quiet` | `Info` | See [Logging](#logging) below. |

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

# Show roughly how much data is moving, not just file counts
cascctl extract /path/to/casc/storage ./out --stats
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

### `pack` / `unpack` - cascctl's own archive format (NOT a real CASC storage)

```sh
cascctl pack <input-dir> <output-pack> [options]
cascctl unpack <pack-dir> <output-dir> [options]
```

`pack` builds a simple content-addressed archive out of a directory of files, and `unpack` reads
one back. **This is cascctl's own format, not a real CASC storage** - the result is only readable
by cascctl's own `unpack`, never by a real game client or any other CASC tool. See
[Why not a real CASC writer?](#why-not-a-real-casc-writer) below for why.

Internally, each file's content is encoded with [BLTE](#why-not-a-real-casc-writer) (the one layer
of the real format that's documented well enough to reproduce) and stored once per unique content
hash under `<output-pack>/data/<hash-prefix>/<hash>.blte`, alongside a `manifest.csv` mapping
relative paths to content hashes. A `cascctl-pack.txt` marker file is dropped at the root so it's
never mistaken for anything else.

| Option | Default | Meaning | Applies to |
|---|---|---|---|
| `--mask <pattern>` | `*` | Wildcard filter on each file's relative path. | both |
| `--existing <skip\|overwrite>` (`pack`) | `skip` | Whether to re-write a content blob that already exists (same hash = same content either way, so `skip` is always safe and faster). | `pack` |
| `--existing <skip\|overwrite\|fail>` (`unpack`) | `skip` | What to do when the destination file already exists, same semantics as `extract`. | `unpack` |
| `--jobs <n>` | up to 8, capped to CPU count | Number of files to pack/unpack concurrently. | both |

```sh
# Pack a directory, then round-trip it back out somewhere else
cascctl pack ./my-files ./my-pack
cascctl unpack ./my-pack ./restored

# Only pack one subtree
cascctl pack ./my-files ./my-pack --mask "textures/*"
```

Re-running `pack` into the same output directory appends new manifest entries rather than
rebuilding the manifest from scratch - prefer a fresh output directory per pack run unless that's
specifically what you want.

#### Why not a real CASC writer?

A real CASC storage needs more than content encoding - it needs a root file, an encoding file, and
index files that are correctly built for that specific title's binary to recognize, plus accurate
build/CDN config. The content-encoding layer (**BLTE**: fixed-size blocks, each zlib-compressed or
stored raw, with an MD5 per block) is well documented and is what `pack`/`unpack` actually
implement. The root/encoding/index layer is not - it varies by title, and there's no established
open-source *writer* for it anywhere; the `CascLib` dependency this project reads with is
explicitly read-only (its BLTE stream type reports `CanWrite => false`). Producing something that
*looks* like a real CASC storage without getting that layer right would just produce output nothing
can actually read - worse than not having the feature - so `pack`/`unpack` are a clearly-labeled,
honest alternative: a real, correct, round-trippable archive, just not a CASC one.

## Logging

Every command accepts `--log-level <level>` to control how much status/progress chatter it
prints to stderr. Levels, lowest to highest verbosity:

| Level | Shows |
|---|---|
| `Error` | Only real failures. |
| `Warning` | + things worth knowing that aren't failures (e.g. no `--listfile` given for a storage that needs one). |
| `Info` (default) | + normal progress: opening the storage, entry counts being scanned/extracted, periodic progress ticks. |
| `Debug` | + extra diagnostic detail (e.g. resolved entry counts after opening storage). |
| `Trace` | + one line per file operation (extracted/skipped/failed each individual entry) - the most detail, useful for debugging a specific file. |

`--quiet` is shorthand for `--log-level Error`; it's ignored if `--log-level` is also given
explicitly. The two aren't independent switches - `--quiet` only exists as a convenient alias for
the common "just tell me about failures" case.

A command's own result or data output is **never** gated by `--log-level` - only supplementary
status chatter is. That means: `list`'s printed entries, `info`'s printed fields, and `extract`'s
final `DONE. total=... extracted=... skipped=... failed=...` summary always print regardless of
log level, and real errors (a failed `get`/`fetch`, or extract's `_errors.log` pointer when
`failed > 0`) always print even under `--log-level Error` / `--quiet`, since `Error` is always the
most-visible level in the scale. Omitting `--log-level` and `--quiet` entirely leaves every
command's output exactly as it is without them - both are purely opt-in.

```sh
cascctl extract /path/to/casc/storage ./out --quiet             # errors only
cascctl extract /path/to/casc/storage ./out --log-level Trace   # one line per file
cascctl list /path/to/casc/storage --log-level Debug            # a bit more detail on storage setup
```

## Performance notes

`extract`/`pack`/`unpack` process files concurrently (`--jobs`, default up to 8, capped to CPU
count). What's actually in place, and what was measured, against a real local storage
(164,537 files, ~19 GB), rather than assumed:

- Output directories are created once per run and cached in memory rather than re-checked on
  every file (this must be done carefully under concurrency - see the comment on
  `CascStorage.Extract`'s `EnsureDirectory` in [CascKit](https://github.com/tinyioda/casckit) for
  a real race this caching introduced and how it's avoided).
- Large files are copied with a 256 KiB buffer instead of the default ~80 KiB.
- Trace-level per-file log lines are skipped entirely (no string formatting) unless
  `--log-level Trace` is actually on, so the logging feature has no hot-path cost at default
  verbosity.
- Measured end to end: 516s baseline -> 504s with the above (~2% faster). The dominant cost is the
  underlying storage read path itself, not per-file overhead in cascctl - so this is a real but
  modest win, not a dramatic one, and that's reported plainly rather than oversold.
- `--jobs` scaling was measured directly (same subset, 1/4/8/16/32 workers): throughput is roughly
  flat from 4 workers up to 32 (~620-650 files/sec either way), with only `--jobs 1` meaningfully
  slower. The default wasn't raised past 8, since more workers measured no benefit for this
  workload and just adds thread-pool overhead for nothing.

## Notes

- All path matching and output uses the platform's native path separator; masks should be written
  accordingly (e.g. `locale\en-us\*` on Windows, `locale/en-us/*` elsewhere).
- On Windows, output paths are automatically long-path-prefixed (`\\?\`, or `\\?\UNC\` for network
  destinations), since CASC trees routinely nest deeper than the 260-character `MAX_PATH` limit.
- `extract` and `get` open each file by its own enumerated content/encoding key rather than
  re-resolving by name, so the exact entry that was found is the one that gets read back.

## Dependencies

- [CascKit](https://github.com/tinyioda/casckit) - the actual CASC-reading/writing engine (storage
  opening, extraction, the pack/unpack format). cascctl is a thin CLI layer on top of it; see that
  repo for its own API and dependencies, including [CascLib](https://github.com/WoW-Tools/CascLib)
  (by TOM_RUS), the pure-managed CASC reader CascKit itself is built on.
- [System.CommandLine](https://github.com/dotnet/command-line-api) (Microsoft, MIT) - command-line
  parsing and help-text generation.

## License

MIT - see [LICENSE](LICENSE). This covers `cascctl`'s own code; see **Dependencies** above for the
libraries it uses.
