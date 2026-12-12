#!/usr/bin/env python3
"""Build the value database (Xenvious/OfflineData/valuedb.json.gz).

Merges three layers per Rockstar job JSON key:
  1. knowledge.json   research, maintained by hand (one entry per line)
  2. facts/*.json     scan of one game build per edition, from ysc-global-updater
  3. xenvious_status  what today's Xenvious code does with each OFFSET_* key

Usage:
  python3 tools/valuedb/build.py                       normal build from the repo files
  python3 tools/valuedb/build.py --research keys.json  one-time import of the research
                                                       into knowledge.json, then build

Standard library only, so it runs wherever gen.py runs.
"""

import argparse
import difflib
import gzip
import json
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent.parent
KNOWLEDGE = HERE / "knowledge.json"
FACTS_DIR = HERE / "facts"
# Which dict the job loader reads each key from (loader_dicts.py).
LOADER_DIR = FACTS_DIR / "loader"
NOTES = HERE / "notes.json"
OUTPUT = REPO / "Xenvious" / "OfflineData" / "valuedb.json.gz"
INI = {
    "enhanced": REPO / "Xenvious" / "OfflineData" / "enhanced" / "offsets.ini",
    "legacy": REPO / "Xenvious" / "OfflineData" / "legacy" / "offsets.ini",
}

FORMAT = 1
# Game version the research was done on. Its globals use the numbering of the
# Enhanced build of that version, so path matching compares against Enhanced only.
RESEARCH_ON = "1.73"

STATUS_RANK = {"has": 3, "part": 2, "miss": 1}
OTHER_AREAS = {None, "", "?", "unaufgeloest"}
# The research named two of its own groupings in German. They are not JSON
# dicts: "struktur" holds keys of sub-structures that several dicts share (blip,
# warp, attach settings; FX keys built from a prefix: <prefix>ClR), and
# "beispiel_familie" holds key families whose names carry numbers (#). Each entry
# gets the dict the loader reads it from; these names are only the fallback.
AREA_NAMES = {"struktur": "shared", "beispiel_familie": "family"}
# An entry the loader reads from several dicts gets AREA_NAMES["struktur"].
# Family keys the 1.73 loader no longer reads (or builds in a way loader_dicts.py
# does not follow); the dict is the one the research names.
FAMILY_DICTS = {"gear#h#h#": "gen", "grtug#": "endcon", "rcdam": "race"}


def rename_area(text):
    """Replaces a German research area name at the start of an id or path segment."""
    if not text:
        return text
    for old, new in AREA_NAMES.items():
        text = re.sub(r"(^|\.)" + re.escape(old) + r"\.", r"\g<1>" + new + ".", text)
    return text


# ---------------------------------------------------------------------------
# Loading

def _no_duplicates(pairs):
    # json.load keeps only the last of two equal keys; that would lose data silently.
    seen = {}
    for k, v in pairs:
        if k in seen:
            raise ValueError("duplicate JSON key %r" % k)
        seen[k] = v
    return seen


def load_json(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f, object_pairs_hook=_no_duplicates)


def english_texts():
    """English research texts by hash of the German text (en.json, written by translate.py).
    Only hashes of texts the research still contains are kept; a changed German text has none."""
    path = HERE / "en.json"
    if not path.exists():
        return {}
    sys.path.insert(0, str(HERE))
    import translate
    used = translate.texts()
    with open(path, encoding="utf-8") as f:
        en = json.load(f)
    return {k: v for k, v in sorted(en.items()) if k in used}


def write_knowledge(entries, path):
    """One entry per line, sorted by id, so a hand edit is a one-line diff."""
    ids = sorted(entries)
    lines = []
    for i, eid in enumerate(ids):
        sep = "," if i < len(ids) - 1 else ""
        lines.append("%s: %s%s" % (
            json.dumps(eid, ensure_ascii=False),
            json.dumps(entries[eid], ensure_ascii=False, separators=(",", ":")),
            sep))
    path.write_text("{\n" + "\n".join(lines) + "\n}\n", encoding="utf-8", newline="\n")


def strict_equal(a, b):
    """== that also tells 1, 1.0 and True apart and compares key order."""
    if type(a) is not type(b):
        return False
    if isinstance(a, dict):
        return list(a) == list(b) and all(strict_equal(a[k], b[k]) for k in a)
    if isinstance(a, list):
        return len(a) == len(b) and all(strict_equal(x, y) for x, y in zip(a, b))
    return a == b


def import_research(src):
    """Copy the research verbatim into knowledge.json and prove nothing was lost."""
    research = load_json(src)
    for eid, entry in research.items():
        if entry.get("id") != eid:
            raise SystemExit("research entry %r has id %r" % (eid, entry.get("id")))
    write_knowledge(research, KNOWLEDGE)
    back = load_json(KNOWLEDGE)
    fields = 0
    bad = []
    if set(back) != set(research):
        bad.append("id sets differ: %d vs %d" % (len(back), len(research)))
    for eid, entry in research.items():
        copy = back.get(eid)
        if copy is None:
            continue
        if list(copy) != list(entry):
            bad.append("%s: field list differs" % eid)
        for field, value in entry.items():
            if field in copy and strict_equal(value, copy[field]):
                fields += 1
            else:
                bad.append("%s.%s differs" % (eid, field))
    if bad:
        raise SystemExit("import check failed:\n  " + "\n  ".join(bad[:50]))
    print("knowledge.json: %d entries, %d fields verified equal to %s"
          % (len(research), fields, pathlib.Path(src).name))
    return len(research), fields


def load_facts():
    facts = {}
    for path in sorted(FACTS_DIR.glob("*.json")):
        data = load_json(path)
        build = data["build"]
        edition = "enhanced" if build.startswith("enhanced-") else "legacy"
        if edition in facts:
            raise SystemExit("two facts files for %s in %s" % (edition, FACTS_DIR))
        facts[edition] = data
    for edition in ("enhanced", "legacy"):
        if edition not in facts:
            raise SystemExit("no facts file for %s in %s" % (edition, FACTS_DIR))
    return facts


def load_loader():
    """{edition: {key: {dict: [paths]}}} from facts/loader/*.json; empty if missing."""
    out = {}
    for path in sorted(LOADER_DIR.glob("*.json")):
        data = load_json(path)
        edition = "enhanced" if data["build"].startswith("enhanced-") else "legacy"
        out[edition] = data["keys"]
    for edition in ("enhanced", "legacy"):
        if edition not in out:
            print("WARNING: no loader map for %s in %s; keys of several dicts stay merged"
                  % (edition, LOADER_DIR))
            out[edition] = {}
    return out


def key_shape(key):
    """cph0i1s2, cph#i#s# and gbv1# all reduce to one shape: numbers become #, and
    separators next to a number (cPRBS#_#_, rcbs#-#) are dropped."""
    s = re.sub(r"\d+", "#", key)
    s = re.sub(r"[_-]?#[_-]?", "#", s)
    return re.sub(r"#+", "#", s)


def loader_shapes(keys):
    """{shape: {dict: [paths]}} merged over every loader key of that shape."""
    out = {}
    for key, dicts in keys.items():
        merged = out.setdefault(key_shape(key), {})
        for d, paths in dicts.items():
            have = merged.setdefault(d, [])
            have.extend(p for p in paths if p not in have)
    return out


def loader_dicts_of(entry, shapes):
    """{dict: [paths]} the loader reads this research key from. Keys of a shared FX
    structure are only suffixes; the loader map has them as *<suffix>."""
    key = entry["key"]
    found = shapes.get(key_shape(key))
    if not found and entry.get("bereich") == "struktur":
        found = shapes.get(key_shape("*" + key))
    return found or {}


def place_grouping(entry, shapes):
    """(area, json path) for a research entry of a German grouping (struktur,
    beispiel_familie), taken from the dicts the loader reads its key from."""
    key = entry["key"]
    dicts = sorted(loader_dicts_of(entry, shapes))
    if not dicts and key in FAMILY_DICTS:
        dicts = [FAMILY_DICTS[key]]
    shown = key
    if entry.get("bereich") == "struktur" and key_shape(key) not in shapes and key_shape("*" + key) in shapes:
        shown = "<prefix>" + key
    if not dicts:
        return AREA_NAMES[entry["bereich"]], "mission.?." + shown
    if len(dicts) == 1:
        return dicts[0], "mission.%s.%s" % (dicts[0], shown)
    return AREA_NAMES["struktur"], "mission.{%s}.%s" % (",".join(dicts), shown)


def field_norm(path):
    """path_norm with constant indices kept: goto.no is Global_4980736[0], which must
    not swallow every other field of Global_4980736."""
    return path_norm(path, keep_constants=True)


def _same_field(path, allowed):
    p = field_norm(path)
    return any(p == a or p.startswith(a + ".") or p.startswith(a + "[") for a in allowed)


def narrow_to_dict(entry, area, fct, loader, ini):
    """Keys like no, loc or head exist in many dicts, and the scan gathers the
    globals of all of them under the one key. Keep only the globals the loader
    fills from this entry's own dict (and the OFFSET_* keys naming them)."""
    key = entry["key"] if entry else None
    if key is None:
        return entry, fct
    fct = dict(fct)
    for edition in ("enhanced", "legacy"):
        dicts = loader_dicts_of(entry, loader[edition])
        if len(dicts) < 2 or area not in dicts or not dicts[area]:
            continue
        allowed = {field_norm(p) for p in dicts[area]}
        if fct[edition]:
            f = dict(fct[edition])
            f["paths"] = [p for p in f.get("paths", []) if _same_field(p, allowed)]
            f["offsets"] = [o for o in f.get("offsets", [])
                            if o in ini[edition] and _same_field(ini[edition][o], allowed)]
            fct[edition] = f
        if edition == "enhanced" and entry.get("global"):
            # Research globals use Enhanced numbering (RESEARCH_ON).
            kept = [g for g in entry["global"] if not is_global(g) or _same_field(g, allowed)]
            entry = dict(entry, **{"global": kept})
    return entry, fct


def split_sections(research, shapes):
    """Some research entries describe one key for many dicts at once and keep one
    section per global ("abschnitte"): cover.no holds the counts of every dict. Each
    section whose global the loader fills from another dict becomes an entry of
    that dict, unless the research already has one."""
    out = {}
    for eid, e in research.items():
        sections = e.get("abschnitte")
        dicts = loader_dicts_of(e, shapes)
        if not sections or len(dicts) < 2:
            continue
        own = area_of(e)
        for g, sec in sections.items():
            for d, paths in dicts.items():
                nid = "%s.%s" % (d, e["key"])
                if d == own or nid in research or nid in out:
                    continue
                if not _same_field(g, {field_norm(p) for p in paths}):
                    continue
                entry = {f: None for f in e}
                entry.update({
                    "id": nid, "key": e["key"], "json_pfad": "mission.%s.%s" % (d, e["key"]),
                    "bereich": d, "bereich_quelle": "section_of:" + eid,
                    "global": sec.get("global") or [g], "typ": e.get("typ"),
                    "dynamisch": e.get("dynamisch"), "funktion": sec.get("funktion"),
                    "controller_hinweis": sec.get("nutzung"), "xenvious": sec.get("xenvious"),
                    "status": sec.get("status") or e.get("status"),
                    "creator_refs": [], "beispiel_keys": [], "nutzung": {}, "bits": [],
                    "enum_werte": [], "abhaengig_von": [], "beeinflusst": [],
                    "jobtypen_mit_nutzung": [], "offene_fragen": [], "xenvious_auto": [],
                    "ist_bitfeld": False,
                })
                out[nid] = entry
    return out


def load_ini_offsets(path):
    offsets = {}
    pattern = re.compile(r'^\s*(OFFSET_\w+)\s*=\s*"(.*)"')
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        m = pattern.match(line)
        if m and m.group(2):
            offsets[m.group(1)] = m.group(2)
    return offsets


def load_status():
    """Layer 3. Written by xenvious_status.py; empty when that module is missing."""
    sys.path.insert(0, str(HERE))
    try:
        import xenvious_status
    except ImportError as e:
        print("WARNING: xenvious_status.py not usable (%s); all statuses are empty" % e)
        return {}, False
    return xenvious_status.collect(REPO), True


# ---------------------------------------------------------------------------
# Matching

def index_free(path, keep_constants=False):
    """Every [..] index becomes [] (brackets may nest: [Global_1[i]]). With keep_constants
    a constant index ([0], [2 /*3*/]) stays as [0], [2]: it names one element."""
    out = []
    depth = 0
    inner = []
    for ch in path:
        if ch == "[":
            if depth == 0:
                inner = []
            depth += 1
        elif ch == "]":
            depth = max(depth - 1, 0)
            if depth == 0:
                const = "".join(inner).split("/*")[0].strip()
                out.append("[%s]" % const if keep_constants and const.isdigit() else "[]")
        elif depth > 0:
            inner.append(ch)
        elif not ch.isspace():
            out.append(ch)
    return "".join(out)


def path_norm(path, keep_constants=False):
    """index_free plus trailing bare indices removed: research writes f_14[i]
    for an array field, the scan writes f_14 for the same field."""
    p = index_free(path, keep_constants)
    while p.endswith("[]"):
        p = p[:-2]
    return p


def _split_indices(path):
    """(base, trailing): path_norm(path, keep_constants=True) split into the part before its
    trailing indices, with mid indices kept as tokens, and the trailing index tokens."""
    p = index_free(path, keep_constants=True)
    tokens = re.findall(r"\[\d*\]|[^\[]+", p)
    trailing = []
    while tokens and tokens[-1].startswith("["):
        trailing.insert(0, tokens.pop())
    return tokens, trailing


def _indices_overlap(a, b):
    """Two index tokens can name the same element: equal, or one of them is variable ([])."""
    return a == b or a == "[]" or b == "[]"


def ini_index(ini):
    """{OFFSET_*: path} -> lookup table for ini_offsets_of, bucketed by the field path
    without any index."""
    by = {}
    for name, path in ini.items():
        if is_global(path):
            base, trailing = _split_indices(path)
            key = "".join("[]" if t.startswith("[") else t for t in base)
            by.setdefault(key, []).append((name, base, trailing))
    return by


def ini_offsets_of(by, path):
    """OFFSET_* keys whose ini path names the same field as path.

    Trailing indices are ignored (the research writes f_14[i] for an array field, the scan
    and the ini often name the array: f_14, or f_169749[i][i]). Constant indices name one
    element: mid-path they must overlap (f_6[0].f_5 matches f_6[j].f_5, not f_6[1].f_5), and
    an ini path that ends in a constant (OFFSET_mcgbs1 = f_112606[0]) only matches a path
    with the same trailing indices. The scan writes f_112606[*] for mcgbs1, mcgbs2 and
    mcgbs3 alike, so overlap there would hang OFFSET_mcgbs1..3 on all three keys."""
    base, trailing = _split_indices(path)
    key = "".join("[]" if t.startswith("[") else t for t in base)
    out = []
    for name, ib, it in by.get(key, []):
        if len(ib) != len(base) or not all(_indices_overlap(x, y) for x, y in zip(ib, base) if x.startswith("[")):
            continue
        if any(t != "[]" for t in it) and it != trailing:
            continue
        out.append(name)
    return out


def is_global(path):
    return isinstance(path, str) and path.startswith("Global_")


def match_entries(research, scan_keys, enh_paths):
    """Returns {research id: (rule, scan key or None)}.

    Rules in order: key, nohash, path, research_only, none. key and nohash run for
    all entries first, so a path match prefers scan keys no other entry owns by name.
    """
    nohash = {}
    for k in scan_keys:
        nohash.setdefault(k.replace("#", ""), []).append(k)

    result = {}
    for eid, e in research.items():
        key = e["key"]
        if key in scan_keys:
            result[eid] = ("key", key)
            continue
        cands = sorted(set(nohash.get(key.replace("#", ""), [])))
        if cands:
            result[eid] = ("nohash", cands[0])

    by_path = {}
    for k, paths in enh_paths.items():
        for p in paths:
            by_path.setdefault(path_norm(p), set()).add(k)
    named = {sk for _, sk in result.values()}

    for eid, e in research.items():
        if eid in result:
            continue
        globals_ = [g for g in e.get("global") or [] if is_global(g)]
        cands = {}
        for i, g in enumerate(globals_):
            for k in by_path.get(path_norm(g), ()):
                cands.setdefault(k, i)
        if cands:
            key = e["key"]
            # Free keys first, then the research's first global (its main one),
            # then the most similar name (blpdrasee -> rsg#ee).
            best = sorted(cands, key=lambda k: (k in named,
                                                cands[k],
                                                -difflib.SequenceMatcher(None, key, k).ratio(),
                                                k))[0]
            result[eid] = ("path", best)
        elif e.get("global"):
            result[eid] = ("research_only", None)
        else:
            result[eid] = ("none", None)
    return result


# ---------------------------------------------------------------------------
# Building

def area_of(entry):
    if entry is None:
        return "other"
    b = entry.get("bereich")
    return "other" if b in OTHER_AREAS else AREA_NAMES.get(b, b)


def facts_for(scan_key, facts):
    out = {"enhanced": None, "legacy": None, "save_only": False, "unresolved": []}
    if scan_key is None:
        return out
    reasons = []
    for edition in ("enhanced", "legacy"):
        data = facts[edition]
        out[edition] = data["keys"].get(scan_key)
        if scan_key in data["save_only"]:
            out["save_only"] = True
        for r in data["unresolved"].get(scan_key, []):
            if r not in reasons:
                reasons.append(r)
    out["unresolved"] = reasons
    return out


def xenvious_for(entry, fct, status, ini_by_path):
    """ini_by_path: {edition: ini_index(offsets.ini)}.

    Offsets come from the scan's own list, and from any offsets.ini path that names the
    same field as a research global or a scanned path. Both sides go through path_norm:
    the research and the scan often name an element (f_17712[j]) where the ini names the
    array (f_17712), or the reverse (OFFSET_gear = f_169749[i][i])."""
    offsets = []
    for edition in ("enhanced", "legacy"):
        for o in (fct[edition] or {}).get("offsets", []):
            if o not in offsets:
                offsets.append(o)
        for p in (fct[edition] or {}).get("paths", []):
            for o in ini_offsets_of(ini_by_path[edition], p):
                if o not in offsets:
                    offsets.append(o)
    if entry is not None:
        # Research globals use Enhanced numbering (RESEARCH_ON).
        for g in entry.get("global") or []:
            if is_global(g):
                for o in ini_offsets_of(ini_by_path["enhanced"], g):
                    if o not in offsets:
                        offsets.append(o)
    offsets.sort()

    best = 0
    uses = []
    seen_uses = set()
    bits = {}
    for o in offsets:
        s = status.get(o) or {}
        best = max(best, STATUS_RANK.get(s.get("status"), 1))
        for u in s.get("uses", []):
            sig = (u.get("file"), u.get("line"), u.get("what"))
            if sig not in seen_uses:
                seen_uses.add(sig)
                uses.append(dict(u, offset=o))
        for bit, bs in (s.get("bits") or {}).items():
            bit = str(bit)
            if STATUS_RANK.get(bs, 0) > STATUS_RANK.get(bits.get(bit), 0):
                bits[bit] = bs
    if offsets:
        st = {3: "has", 2: "part", 1: "miss"}[max(best, 1)]
    elif entry is not None and entry.get("status") == "nicht_genutzt":
        st = "na"
    else:
        st = "miss"
    bits = {k: bits[k] for k in sorted(bits, key=lambda b: (len(b), b))}
    return {"offsets": offsets, "status": st, "uses": uses, "bits": bits}


def load_notes(valid_ids):
    data = load_json(NOTES)
    per_id = {}
    for n in data["notes"]:
        note = {k: v for k, v in n.items() if k != "ids"}
        for eid in n["ids"]:
            if eid not in valid_ids:
                raise SystemExit("notes.json: unknown entry id %r" % eid)
            per_id.setdefault(eid, []).append(note)
    return per_id


def edition_label(build):
    return build[len("enhanced-"):] if build.startswith("enhanced-") else build


def previous_output():
    if not OUTPUT.exists():
        return None
    try:
        with gzip.open(OUTPUT, "rt", encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def report_changes(old, new):
    """After a game update: which entries got other facts or another match, so
    only those need new research."""
    if old is None:
        return
    o = {e["id"]: e for e in old.get("entries", [])}
    n = {e["id"]: e for e in new["entries"]}
    added = sorted(set(n) - set(o))
    removed = sorted(set(o) - set(n))
    facts_changed = sorted(i for i in set(o) & set(n)
                           if o[i]["facts"] != n[i]["facts"])
    match_changed = sorted(i for i in set(o) & set(n)
                           if (o[i]["match"], o[i]["scan_key"]) != (n[i]["match"], n[i]["scan_key"]))
    if old.get("game") != new["game"]:
        print("game: %s -> %s" % (old.get("game"), new["game"]))
    print("changes since last build: %d new, %d gone, %d facts changed, %d match changed"
          % (len(added), len(removed), len(facts_changed), len(match_changed)))
    for title, ids in (("new", added), ("gone", removed),
                       ("match changed", match_changed), ("facts changed", facts_changed)):
        if ids:
            more = " ..." if len(ids) > 20 else ""
            print("  %s: %s%s" % (title, ", ".join(ids[:20]), more))


def build():
    research = load_json(KNOWLEDGE)
    facts = load_facts()
    status, have_status = load_status()

    scan_keys = set()
    for data in facts.values():
        scan_keys |= set(data["keys"]) | set(data["save_only"]) | set(data["unresolved"])
    enh_paths = {k: v["paths"] for k, v in facts["enhanced"]["keys"].items()}

    ini_offsets = {edition: load_ini_offsets(ini) for edition, ini in INI.items()}
    ini_by_path = {edition: ini_index(ini_offsets[edition]) for edition in INI}
    loader = {edition: loader_shapes(keys) for edition, keys in load_loader().items()}

    research.update(split_sections(research, loader["enhanced"]))
    matches = match_entries(research, scan_keys, enh_paths)
    claimed = {sk for _, sk in matches.values() if sk}
    scan_only = sorted(scan_keys - claimed)

    rows = []
    for eid, entry in research.items():
        rule, sk = matches[eid]
        rows.append((eid, entry["key"], entry, rule, sk))
    for sk in scan_only:
        rows.append(("scan." + sk, sk, None, "scan_only", sk))
    rows.sort(key=lambda r: r[0])

    notes = load_notes({r[0] for r in rows})
    entries = []
    taken = {r[0] for r in rows}
    for eid, key, entry, rule, sk in rows:
        fct = facts_for(sk, facts)
        area = area_of(entry)
        if entry is not None and entry.get("bereich") in AREA_NAMES:
            area, path = place_grouping(entry, loader["enhanced"] or loader["legacy"])
            entry = dict(entry, json_pfad=path)
        entry, fct = narrow_to_dict(entry, area, fct, loader, ini_offsets)
        out_id = eid
        if entry is not None and entry.get("bereich") in AREA_NAMES:
            out_id = "%s.%s" % (area, key)
            if out_id in taken:
                out_id = rename_area(eid)
            taken.add(out_id)
        entries.append({
            "id": out_id,
            "key": key,
            "area": area,
            "match": rule,
            "scan_key": sk,
            "research": entry,
            "facts": fct,
            "xenvious": xenvious_for(entry, fct, status, ini_by_path),
            "notes": notes.get(eid, []),
            "en": {},
        })

    db = {
        "format": FORMAT,
        "game": {ed: edition_label(facts[ed]["build"]) for ed in ("enhanced", "legacy")},
        "research_on": RESEARCH_ON,
        # Before "entries": the app reads it first to make the English texts searchable.
        "en": english_texts(),
        "entries": entries,
    }

    old = previous_output()
    raw = json.dumps(db, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    # mtime=0 keeps the file byte-identical when nothing changed.
    packed = gzip.compress(raw, compresslevel=9, mtime=0)
    OUTPUT.write_bytes(packed)
    report_changes(old, db)

    counts = {}
    for e in entries:
        counts[e["match"]] = counts.get(e["match"], 0) + 1
    xs = {}
    for e in entries:
        xs[e["xenvious"]["status"]] = xs.get(e["xenvious"]["status"], 0) + 1
    print("entries: %d (research %d, scan-only %d)" % (len(entries), len(research), len(scan_only)))
    print("match: " + ", ".join("%s %d" % (k, counts[k]) for k in sorted(counts)))
    print("xenvious status: " + ", ".join("%s %d" % (k, xs[k]) for k in sorted(xs))
          + ("" if have_status else " (no xenvious_status.py)"))
    print("notes on %d entries" % len(notes))
    print("%s: %d bytes gzipped (%d raw)" % (OUTPUT.relative_to(REPO), len(packed), len(raw)))
    return db


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--research", metavar="KEYS_JSON",
                    help="one-time import of the research keys.json into knowledge.json")
    args = ap.parse_args()
    if args.research:
        import_research(args.research)
    build()


if __name__ == "__main__":
    main()
