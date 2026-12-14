#!/usr/bin/env python3
"""Reads which JSON dict each key is loaded from, and into which global.

The ysc-global-updater scan (facts/*.json) collects paths per bare key name. Keys
like "no", "loc" or "head" exist in many dicts (ene.no, veh.no, obj.no, ...), so
the scan hands every entry with that name the globals of all of them. This tool
reads the job loader (fmmc_launcher.c) of one build and records, per key and
dict, the globals the loader writes. Keys the loader builds at run time
("cph" + team + "i" + instance + "s" + slot) are written with # per number,
the way the research names them (cph#i#s#).

    python3 loader_dicts.py SCRIPTS_DIR OUT.json

SCRIPTS_DIR is one build folder of ysc-global-updater/scripts. The output goes
to facts/loader/<build>.json and is read by build.py.
"""
import json
import pathlib
import re
import sys

FUNC = re.compile(r"^\S.*\b(func_\d+)\(([^)]*)\)\s*(?://.*)?$")
# The Enhanced decompiler adds the name of known hashes: "usj" /*Stunt Jump*/.
NOTE = r"(?:\s*/\*[^*]*\*/)?"
GET_DICT = re.compile(r"(\w+) = DATAFILE::DATADICT_GET_DICT\(\*?&?(\w+), \"(\w+)\"" + NOTE + r"\)")
CALL = re.compile(r"\b(func_\d+)\(([^;]*)\)")
# Enhanced decompiles text labels as TEXT_LABEL_*, Legacy as String*/IntToString.
LABEL_SET = re.compile(r"(?:TEXT_LABEL_ASSIGN_STRING|StringCopy)\(&(\w+), \"([^\"]*)\"")
LABEL_ADD = re.compile(r"(?:TEXT_LABEL_APPEND_STRING|StringConCat)\(&(\w+), \"([^\"]*)\"")
LABEL_INT = re.compile(r"(?:TEXT_LABEL_APPEND_INT|StringIntConCat)\(&(\w+),")
# A label started from a variable: the prefix comes from the caller (wrp, pmsFX, ...).
LABEL_SET_VAR = re.compile(r"(?:TEXT_LABEL_ASSIGN_STRING|StringCopy)\(&(\w+), (?!\")[^,]+,")
LABEL_INT_SET = re.compile(r"(?:TEXT_LABEL_ASSIGN_INT|IntToString)\(&(\w+),")
READ = re.compile(r"DATAFILE::DATADICT_GET_(INT|FLOAT|BOOL|VECTOR|STRING|ARRAY)\(\*?(&?)(\w+), (?:\"(\w+)\"" + NOTE + r"|&(\w+))\)")
ARRAY_READ = re.compile(r"DATAFILE::DATAARRAY_GET_(?:INT|FLOAT|BOOL|VECTOR|STRING)\((\w+),")
TARGET = re.compile(r"^\s*(Global_[^=]+?) = ")


def parse(path):
    lines = path.read_text(encoding="utf-8", errors="replace").split("\n")
    funcs = []          # (name, params, body lines)
    cur = None
    for line in lines:
        m = FUNC.match(line)
        if m:
            params = [p.strip().split()[-1].lstrip("*&") for p in m.group(2).split(",") if p.strip()]
            cur = (m.group(1), params, [])
            funcs.append(cur)
        elif cur:
            cur[2].append(line)
    return funcs


def handles_of(funcs):
    """{func: {parameter: {dict names}}}: dict handles a function gets from its
    callers. A shared helper (blip, warp, attach settings) is called for many
    dicts, so a parameter can stand for several. Repeated until nothing new is found."""
    calls = []          # (caller, callee, [(arg index, local var)], {var: dict} at the call)
    for name, _, body in funcs:
        h = {}
        for line in body:
            m = GET_DICT.search(line)
            if m:
                h[m.group(1)] = m.group(3)
            for c in CALL.finditer(line):
                args = [a.strip().lstrip("*&") for a in c.group(2).split(",")]
                calls.append((name, c.group(1), args, dict(h)))
    params = {name: p for name, p, _ in funcs}
    passed = {name: {} for name in params}
    changed = True
    while changed:
        changed = False
        for caller, callee, args, h in calls:
            if callee not in params:
                continue
            for i, a in enumerate(args):
                if i >= len(params[callee]):
                    break
                ds = {h[a]} if a in h else passed[caller].get(a, set())
                p = params[callee][i]
                have = passed[callee].setdefault(p, set())
                if not ds <= have:
                    have |= ds
                    changed = True
    return passed


def scan(funcs, handles):
    out = {}

    def add(key, dict_name, target):
        paths = out.setdefault(key, {}).setdefault(dict_name, [])
        if target and target not in paths:
            paths.append(target)

    for name, _, body in funcs:
        h = {p: set(ds) for p, ds in handles.get(name, {}).items() if ds}
        labels = {}
        arrays = {}     # array var -> (key, dict)
        for i, line in enumerate(body):
            m = GET_DICT.search(line)
            if m:
                h[m.group(1)] = {m.group(3)}
            m = LABEL_SET.search(line)
            if m:
                labels[m.group(1)] = m.group(2)
            m = LABEL_SET_VAR.search(line)
            if m:
                labels[m.group(1)] = "*"
            m = LABEL_INT_SET.search(line)
            if m:
                labels[m.group(1)] = "#"
            # Label builders: func_7549(&key, "lft", i) writes "lft" + i.
            for c in CALL.finditer(line):
                args = [a.strip() for a in c.group(2).split(",")]
                if len(args) >= 2 and args[0].startswith("&") and re.fullmatch(r'"\w*"', args[1]):
                    labels[args[0][1:]] = args[1].strip('"') + "#" * sum(1 for a in args[2:] if a != "-1")
            m = LABEL_ADD.search(line)
            if m and m.group(1) in labels:
                labels[m.group(1)] += m.group(2)
            m = LABEL_INT.search(line)
            if m and m.group(1) in labels:
                labels[m.group(1)] += "#"
            for r in READ.finditer(line):
                kind, _, handle, literal, label = r.groups()
                ds = h.get(handle)
                key = literal if literal is not None else labels.get(label)
                if not ds or not key:
                    continue
                if kind == "ARRAY":
                    a = re.match(r"\s*(\w+) = ", line)
                    if a:
                        arrays[a.group(1)] = (key, ds)
                    for d in ds:
                        add(key, d, None)
                    continue
                t = TARGET.match(line)
                for d in ds:
                    add(key, d, t.group(1).strip() if t else None)
            for r in ARRAY_READ.finditer(line):
                if r.group(1) in arrays:
                    t = TARGET.match(line)
                    key, ds = arrays[r.group(1)]
                    for d in ds:
                        add(key, d, t.group(1).strip() if t else None)
            # Read helpers get the built key and the dict handle as arguments, and
            # usually the global to fill: func_7267(&key, &Global_..., dict, ...).
            if "DATADICT_GET_" not in line:
                for c in CALL.finditer(line):
                    args = [a.strip() for a in c.group(2).split(",")]
                    names = [a.lstrip("*&") for a in args]
                    keys = [labels[n] for n in names if n in labels and a_is_ref(args, n)]
                    if not keys:
                        # func_7267("pPTC", &Global_..., &dict, ...): the key as a literal.
                        keys = [a.strip('"') for a in args if re.fullmatch(r'"\w+"', a)]
                    dicts = [h[n] for n in names if n in h]
                    if len(keys) == 1 and len(dicts) == 1:
                        target = next((a.lstrip("&") for a in args if a.lstrip("&").startswith("Global_")), None)
                        for d in dicts[0]:
                            add(keys[0], d, target)
    return out


def a_is_ref(args, name):
    return "&" + name in args


def main():
    src = pathlib.Path(sys.argv[1]) / "fmmc_launcher.c"
    funcs = parse(src)
    data = scan(funcs, handles_of(funcs))
    out = {"build": pathlib.Path(sys.argv[1]).name, "keys": {k: data[k] for k in sorted(data)}}
    pathlib.Path(sys.argv[2]).write_text(json.dumps(out, indent=1, sort_keys=True) + "\n", encoding="utf-8")
    multi = sum(1 for v in data.values() if len(v) > 1)
    print("%s: %d keys, %d in several dicts" % (src, len(data), multi))


if __name__ == "__main__":
    main()
