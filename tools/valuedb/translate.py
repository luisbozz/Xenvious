#!/usr/bin/env python3
"""English texts for the value database.

The research texts are German. The page shows them in English for every UI
language except German. Translations are stored in en.json keyed by a hash of
the German text, so the German research stays untouched and a changed German
text simply has no English until it is translated again.

  translate.py extract OUTDIR [--size N]   write packages in_NNN.json ({hash: german}) of untranslated texts
  translate.py merge OUTDIR                add OUTDIR/out_*.json ({hash: english}) to en.json after checks
  translate.py check                       report coverage and token problems of en.json
"""
import argparse
import glob
import hashlib
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KNOWLEDGE = os.path.join(HERE, "knowledge.json")
EN = os.path.join(HERE, "en.json")

# Research fields the page shows; everything else stays German only.
FIELDS = ("funktion", "wertebereich", "default", "controller_hinweis", "typ_detail")
GERMAN = re.compile(r"[äöüßÄÖÜ]|\b(und|der|die|das|nicht|wird|ist|mit|bei|oder|wenn|nur|auf|für|ein|eine|kein|keine|noch|aus)\b")
# Code tokens that must survive translation unchanged.
TOKEN = re.compile(r"\b(?:Global_\d+|[fL]_?\d+|func_\d+|[iu]?Local_\d+|[A-Z][A-Z0-9]*_[A-Z0-9_]+|0x[0-9A-Fa-f]+)\b")


def key(text):
    return hashlib.sha1(text.encode("utf-8")).hexdigest()[:16]


def texts(dev=True):
    """Every German text the page shows, once. dev=False leaves out the developer notes
    (controller hint, Xenvious suggestion), which are translated last."""
    out = {}

    def add(v):
        if isinstance(v, str) and v.strip() and GERMAN.search(v):
            out[key(v)] = v

    with open(KNOWLEDGE, encoding="utf-8") as f:
        research = json.load(f)
    # build.py turns research sections into entries of their own dict (cover.no ->
    # veh.no); their texts are shown too.
    import build
    loader = build.load_loader()
    research.update(build.split_sections(research, build.loader_shapes(loader["enhanced"])))
    for r in research.values():
        if isinstance(r, dict):
            for k in FIELDS:
                if dev or k != "controller_hinweis":
                    add(r.get(k))
            for q in r.get("offene_fragen") or []:
                add(q)
            for b in r.get("bits") or []:
                if isinstance(b, dict):
                    add(b.get("funktion"))
            for v in r.get("enum_werte") or []:
                if isinstance(v, dict):
                    add(v.get("bedeutung"))
            x = r.get("xenvious")
            if dev and isinstance(x, dict):
                add(x.get("empfehlung"))
    return out


def load_en():
    if os.path.exists(EN):
        with open(EN, encoding="utf-8") as f:
            return json.load(f)
    return {}


def save_en(en):
    with open(EN, "w", encoding="utf-8") as f:
        f.write("{\n")
        items = sorted(en.items())
        for i, (k, v) in enumerate(items):
            f.write("  " + json.dumps(k) + ": " + json.dumps(v, ensure_ascii=False) + ("," if i < len(items) - 1 else "") + "\n")
        f.write("}\n")


def problems(de, en):
    if not isinstance(en, str) or not en.strip():
        return ["empty"]
    missing = sorted(set(TOKEN.findall(de)) - set(TOKEN.findall(en)))
    out = ["token " + t for t in missing]
    if len(en) < len(de) * 0.4 and len(de) > 60:
        out.append("too short")
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["extract", "merge", "check"])
    ap.add_argument("dir", nargs="?")
    ap.add_argument("--size", type=int, default=20000)
    ap.add_argument("--no-dev", action="store_true", help="extract without the developer notes")
    a = ap.parse_args()
    src = texts(not a.no_dev) if a.cmd == "extract" else texts()
    en = load_en()
    if a.cmd == "extract":
        os.makedirs(a.dir, exist_ok=True)
        todo = sorted((k, v) for k, v in src.items() if k not in en)
        pack, size, n = {}, 0, 0
        for k, v in todo:
            pack[k] = v
            size += len(v)
            if size >= a.size:
                json.dump(pack, open(os.path.join(a.dir, "in_%03d.json" % n), "w", encoding="utf-8"), ensure_ascii=False, indent=0)
                pack, size, n = {}, 0, n + 1
        if pack:
            json.dump(pack, open(os.path.join(a.dir, "in_%03d.json" % n), "w", encoding="utf-8"), ensure_ascii=False, indent=0)
            n += 1
        print("texts %d, untranslated %d (%d chars), packages %d" % (len(src), len(todo), sum(len(v) for _, v in todo), n))
    elif a.cmd == "merge":
        added, bad = 0, {}
        for p in sorted(glob.glob(os.path.join(a.dir, "out_*.json"))):
            for k, v in json.load(open(p, encoding="utf-8")).items():
                if k not in src:
                    continue
                pr = problems(src[k], v)
                if pr:
                    bad[k] = pr
                    continue
                en[k] = v
                added += 1
        save_en(en)
        print("added %d, rejected %d, coverage %d/%d" % (added, len(bad), sum(1 for k in src if k in en), len(src)))
        json.dump(bad, open(os.path.join(a.dir, "rejected.json"), "w"), indent=1)
    else:
        miss = [k for k in src if k not in en]
        bad = {k: problems(src[k], en[k]) for k in src if k in en and problems(src[k], en[k])}
        print("coverage %d/%d, problems %d, stale %d" % (len(src) - len(miss), len(src), len(bad), sum(1 for k in en if k not in src)))


if __name__ == "__main__":
    sys.exit(main())
