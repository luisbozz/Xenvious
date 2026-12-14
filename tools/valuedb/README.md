# Value database

Everything known about each key of a Rockstar job JSON (`vbs5`, `irbs`,
`cgsBS`, ...), merged into `Xenvious/OfflineData/valuedb.json.gz`, which the app
will show as a searchable page.

## Layers

| File | What it is | Who changes it |
|---|---|---|
| `knowledge.json` | The research: meaning of each key, its bits and values, dependencies, open questions. German texts. One entry per line, sorted by id, so a hand edit is a one-line diff. Its `xenvious` field describes an old state of the code and is kept only as research history; the current status is layer 3. | By hand |
| `facts/*.json` | The scan of one game build per edition by ysc-global-updater: paths, bits and values the scripts use, which scripts read the key, matching `OFFSET_*` keys, save-only and unresolved keys. | Generated, never edit |
| `xenvious_status.py` | Reads today's code: for every `OFFSET_*` key in `offsets.ini`, whether Xenvious edits it fully, partly or not at all, and where. | Runs at every build |
| `facts/loader/*.json` | Per key, the JSON dicts the job loader (`fmmc_launcher.c`) reads it from and the globals it fills, one file per edition. Written by `loader_dicts.py`. | Generated, never edit |
| `notes.json` | Short notes attached to entries by id, mainly research errors the scan found, with evidence `file:line`. | By hand |

`build.py` merges them. Each research entry is matched to a scan key by the
first rule that fits, and the rule is recorded as `match`:

1. `key`: same key name.
2. `nohash`: same name once `#` is removed (the scan writes `#` where the game appends a number).
3. `path`: same global once every `[..]` index is `[]` and trailing indices are dropped. Research globals use Enhanced numbering, so only Enhanced paths are compared.
4. `research_only`: the research has a global, no scan key fits.
5. `none`: the research has no global.

Scan keys no research entry claims become entries of their own (`scan.<key>`,
`match` `scan_only`, `research` null). Nothing from either side is dropped.

An entry's `xenvious.offsets` are the scan's own `offsets` list plus every
`OFFSET_*` key whose `offsets.ini` path names the same field as a research
global (Enhanced ini) or a scanned path (ini of the same edition). Trailing
indices are ignored on both sides (`f_17712[j]` and `f_17712` are one field);
constant indices name one element (`f_6[0].f_5` is not `f_6[1].f_5`), and an
ini path ending in a constant (`OFFSET_mcgbs1 = f_112606[0]`) only matches the
same trailing index. The entry's status is the best status of its offsets.

## Keys of several dicts

The scan collects paths per bare key name, but `no`, `loc`, `head` and many
more exist in several dicts (`ene.no`, `veh.no`, ...). For such a key `build.py`
keeps only the paths, research globals and `OFFSET_*` keys the loader fills
from the entry's own dict. A research entry that describes the key for many
dicts at once, with one section per global (`abschnitte`, e.g. `cover.no`),
also gives an entry to each other dict the loader reads it from.

The research grouped some keys under German names that are no dicts:
`struktur` (sub-structures several dicts share, and FX keys built from a
prefix: `<prefix>ClR`) and `beispiel_familie` (key families with numbers,
`cph#i#s#`). Each gets the dict the loader reads it from (`gen.#cmrt#`); keys
of several dicts go to the area `shared`.

## Rebuild

```sh
python3 tools/valuedb/build.py
```

Commit `Xenvious/OfflineData/valuedb.json.gz` with the change that caused it.
The gzip is written without a timestamp, so an unchanged database gives an
unchanged file.

`--research PATH` was only used once, to import the research into
`knowledge.json`; it checks every field of every entry against the source.

## After a GTA update

1. Run ysc-global-updater for the new build of each edition and replace the
   two files in `facts/` with its `data/valuekeys/*.json`. Then run
   `python3 loader_dicts.py <ysc-global-updater>/scripts/<build> facts/loader/<build>.json`
   for both builds and remove the old loader files.
2. Run `build.py`. It prints which entries are new, gone, or got other facts
   or another match since the last build.
3. Research only those entries and edit them in `knowledge.json`. Global
   numbers in the research may shift with a build; `path` matches can then
   fall back to `research_only` and show up in the "match changed" list.
