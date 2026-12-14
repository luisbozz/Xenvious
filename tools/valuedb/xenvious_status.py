#!/usr/bin/env python3
"""Xenvious side of the value database: which OFFSET_* keys today's code uses, and how.

collect(repo_root) -> {"OFFSET_veh_vbs5": {"status": "has|part|miss", "uses": [...], "bits": {...}, ...}}

How an offset reaches the code: OffsetLoader.cs copies d.OFFSETS.<key> into a static field of
GTA.Offsets.Editor (GTA.cs). Pages, option cards and helper classes then read or write the game
through that field, directly or through a property/local that holds it (V5 => ...Vehicle.vbs5).
This module follows those two steps with plain text matching over Xenvious/**/*.cs, and then
helper methods (Rules.SetText -> TextBase -> txt1) to the controls that call them. It is a
heuristic, not a C# parser; what it cannot see is listed in LIMITS.

Status:
  has  - a control writes it: an option-card/rule-option entry, or a write on a page/control
  part - referenced, but only read, only written by bulk code (copy, move, presets, map
         rebuild, bulk helper methods), only by helper classes no UI calls, or a UI writes
         some of the bits the game reads
  miss - the field is never used outside its declaration and the loader
Per bit (literal bit index next to the field): has / part as above; with facts in
tools/valuedb/facts/ the bits the game reads but no code touches are listed as miss.

Run directly to print counts: python3 tools/valuedb/xenvious_status.py [repo_root]
"""

import json
import pathlib
import re
import sys

LIMITS = [
    "Bit indices computed at run time (loops, bit tables kept apart from the field) are not known: such a UI counts the field as has, its bits without a literal switch as part.",
    "Reflection is only seen as typeof(...Editor).GetField(\"name\" [+ number]) (MenuBitsView's menubs fields).",
    "Methods outside bulk files are followed to their callers: Class.Method(...) or a bare call from the same class, matched by name and argument count (overloads with the same count are not told apart). Calls through an instance (obj.Method()), delegates and tables of fields (MissionFlagUses) are not followed.",
    "A helper method writes a field when a use of it there is a write, or when the field is only an address there and the method (up to SMALL_METHOD lines) has any Set/Write/... call. Such a method that reads one field and writes another can count as writing both.",
    "Helper methods that name more than NARROW fields (strides and counts not counted), or whose name says bulk (BULK_METHOD: Add, Delete, Copy, Clear, Load, ...), do not pass their fields on: the button that calls them counts as no control for those fields.",
    "A line is judged as a whole: a line that reads one field and writes another counts as a write for both.",
    "Statements split over several lines are judged by the line that names the field.",
    "Aliases: a property/local/assignment that holds the field's address (also new Global(field ...) and ?: branches), followed two steps. A member alias is also seen as Class.alias (nested class F in PropOptionsCard); from other files only when it is public or internal.",
    "Bare names (using static ...Editor) are skipped where a local or parameter of the same name is declared; other collisions are possible.",
    "Stride and count keys (*_NEXT, number) count as has when they are part of an address a UI writes.",
    "Bulk is decided by file name (Copy, Mover, CreatorMap, Preset, Backup, Template, JobLoader, ...), not by what the code does.",
    "Offsets used only by script patches, AOB scans or the generator (not through OffsetLoader) show as miss.",
]

# Files whose writes are bulk code: copy jobs, movers, presets, map rebuild and backup, loaders.
BULK_FILE = re.compile(r"(Copy|Mover|Move|CreatorMap|Preset|Backup|Rebuild|Import|Export|Clone|Template|JobLoader|JobDatafile|"
                       r"nrcidcopy|Freezer|Restore|Swap)", re.I)
# Entry builders of the option tables (TableOptionsCard, RuleOptions): each one is a control.
CONTROL_BUILDERS = {"B", "I", "F", "C", "CD", "CI", "Flag", "Vector", "Teams", "Link", "Bit", "Number", "Choice", "Doc"}
READ_BUILDERS = {"Needs", "RuleBitSet", "MenuIs", "When"}
WRITE_CALL = re.compile(r"\b(?:write\w*|Write\w*|Set\w*|Toggle\w*|Clear\w*|Reset\w*|Fill\w*|Copy\w*)\s*(?:<[^>()]*>)?\s*\(")
READ_CALL = re.compile(r"\b(?:checkbinary|Get\w*|Read\w*)\s*(?:<[^>()]*>)?\s*\(")
CHAIN = re.compile(r"(?<![\w.])(?:global::)?[A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)*")
DECL = re.compile(r"^\s*((?:(?:private|public|protected|internal|static|readonly)\s+)*)"
                  r"(?:long|int|var|Global|Func<long>|long\s*\[\s*\])\s+(\w+)\s*(=>|=)\s*(.+)$")
LOADER = re.compile(r"GTA\.Offsets\.Editor\.([\w.]+(?:\[\"\w+\"\])?)\s*=\s*d\.OFFSETS\.(\w+)\s*(?:\+\s*(\d+))?")
INI_KEY = re.compile(r"^(OFFSET_\w+)\s*=\s*(.*?)\s*$")
CTRL_NAME = re.compile(r"\b((?:cb|tb|dd|chk|btn)_?[A-Za-z]\w{2,})\b")


CLASS_DECL = re.compile(r"\b(?:class|struct|interface|record)\s+(\w+)")
METHOD_DECL = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|static|override|virtual|abstract|"
                         r"async|sealed|new|extern|unsafe|partial|readonly)\s+)*(?:(?:\([^()]*\)|[\w.]+(?:<[^()]*?>)?)(?:\[\])*\??\s+)?"
                         r"(\w+)\s*(?:<[^()<>]*>)?\s*\(")
NOT_METHOD = {"if", "while", "for", "foreach", "switch", "catch", "using", "lock", "return", "new", "else", "throw",
              "await", "yield", "nameof", "typeof", "sizeof", "default", "base", "this", "when", "get", "set", "fixed",
              "public", "private", "protected", "internal", "static", "readonly", "override", "virtual", "async"}
PROP_DECL = re.compile(r"^\s*(?:(?:public|private|protected|internal|static|override|virtual|abstract|sealed|new)\s+)*"
                       r"(?:\([^()]*\)|[\w.]+(?:<[^()]*?>)?)(?:\[\])*\??\s+(\w+)\s*(?:\{.*)?$")
NOT_PROP = re.compile(r"\b(?:enum|event|delegate|const|using|namespace|return|else|new\s+\w+\s*[({])\b|=(?!>)")
ASSIGN = re.compile(r"(?<![\w.])(?:(\w+)\s*\.\s*)?(\w+)\s*(?:[+\-|&^]?=)(?![=>])")
CALL = re.compile(r"(?<![\w])(\w+)\s*(?:<[^<>()]*>)?\s*\(")


def _arity(text, open_at, params=False):
    """(min, max) number of arguments in the parenthesis that opens at text[open_at];
    (0, inf) when it does not close in text. For a parameter list, parameters with a default
    count as optional and params as any number."""
    depth, angle, args, cur = 0, 0, [], []
    for k in range(open_at, len(text)):
        c = text[k]
        if c in "([{":
            depth += 1
            if depth == 1:
                continue
        elif c in ")]}":
            depth -= 1
            if depth == 0:
                args.append("".join(cur).strip())
                if args == [""]:
                    return 0, 0
                if not params:
                    return len(args), len(args)
                if any(re.match(r"params\b", a) for a in args):
                    return sum(1 for a in args if "=" not in a and not a.startswith("params")), float("inf")
                return sum(1 for a in args if "=" not in a), len(args)
        elif params and c == "<":
            angle += 1
        elif params and c == ">":
            angle -= 1
        elif c == "," and depth == 1 and angle <= 0:
            args.append("".join(cur)); cur = []
            continue
        if depth >= 1:
            cur.append(c)
    return 0, float("inf")


def _strip(line, state):
    """Line without comments; string literals replaced by "" and returned separately.
    state["block"] carries an open /* comment to the next line."""
    out, lits, i, n = [], [], 0, len(line)
    while i < n:
        if state["block"]:
            j = line.find("*/", i)
            if j < 0:
                return "".join(out), lits
            state["block"], i = False, j + 2
            continue
        c = line[i]
        if line.startswith("//", i):
            break
        if line.startswith("/*", i):
            state["block"], i = True, i + 2
            continue
        if c == '"' or (c in "@$" and i + 1 < n and line[i + 1] == '"') or (line.startswith("$@", i) or line.startswith("@$", i)):
            verbatim = "@" in line[i:i + 2]
            while line[i] != '"':
                i += 1
            i += 1
            buf = []
            while i < n:
                if verbatim and line.startswith('""', i):
                    buf.append('"'); i += 2; continue
                if not verbatim and line[i] == "\\" and i + 1 < n:
                    buf.append(line[i:i + 2]); i += 2; continue
                if line[i] == '"':
                    i += 1; break
                buf.append(line[i]); i += 1
            lits.append("".join(buf))
            out.append('""')
            continue
        if c == "'" and i + 2 < n:
            j = line.find("'", i + 1 + (1 if line[i + 1] == "\\" else 0))
            if j > i:
                out.append("' '"); i = j + 1; continue
        out.append(c); i += 1
    return "".join(out), lits


def _ini(path):
    keys, section = {}, None
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        s = raw.strip()
        if s.startswith("["):
            section = s.strip("[]")
            continue
        m = INI_KEY.match(s)
        if section == "OFFSETS" and m:
            keys[m.group(1)] = m.group(2).strip('"')
    return keys


def _gta_fields(text):
    """Relative names (below GTA.Offsets.Editor) of every field declared in GTA.cs."""
    fields, stack, depth, pending = set(), [], 0, None
    for raw in text.splitlines():
        line, _ = _strip(raw, {"block": False})
        m = re.search(r"\bclass\s+(\w+)", line)
        if m:
            pending = m.group(1)
        for ch in line:
            if ch == "{":
                depth += 1
                if pending:
                    stack.append((pending, depth)); pending = None
            elif ch == "}":
                if stack and stack[-1][1] == depth:
                    stack.pop()
                depth -= 1
        names = [s for s, _ in stack]
        if names[:3] == ["GTA", "Offsets", "Editor"] or names[:2] == ["Offsets", "Editor"]:
            rel = names[names.index("Editor") + 1:]
            d = re.match(r"\s*(?:public|internal)\s+(?:static\s+|const\s+)[\w<>\[\], ]+?\s+(\w+)\s*(?:=|;)", line)
            if d and not m:
                fields.add(".".join(rel + [d.group(1)]))
    return fields


def _file_kind(rel):
    name = rel.rsplit("/", 1)[-1]
    if BULK_FILE.search(name):
        return "bulk"
    if rel.startswith(("Xenvious/Controls/", "Xenvious/MainWindow/", "Xenvious/ViewModels/")) or name in ("MainWindow.xaml.cs", "RuleOptions.cs"):
        return "ui"
    return "helper"


def _facts_bits(repo):
    """Bits the game reads, per OFFSET_* key, from the scan files in tools/valuedb/facts/ (optional)."""
    bits = {}
    for f in sorted((repo / "tools" / "valuedb" / "facts").glob("*.json")):
        try:
            data = json.loads(f.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            continue
        for entry in data.get("keys", {}).values():
            got = {b for lst in entry.get("bits", {}).values() for b in lst}
            for off in entry.get("offsets", []):
                bits.setdefault(off, set()).update(got)
    return bits


def _rule_option_bits(repo):
    """rule_options.json: option label -> bits (union of both editions)."""
    out = {}
    for ed in ("enhanced", "legacy"):
        p = repo / "Xenvious" / "OfflineData" / ed / "rule_options.json"
        if p.exists():
            for label, o in json.loads(p.read_text(encoding="utf-8-sig")).items():
                if isinstance(o, dict) and isinstance(o.get("bit"), int):
                    out.setdefault(label, set()).add(o["bit"])
    return out


class _File:
    def __init__(self, rel, text):
        self.rel = rel
        self.kind = _file_kind(rel)
        self.lines, self.lits, self.depth = [], [], []
        state, depth = {"block": False}, 0
        for raw in text.splitlines():
            s, lits = _strip(raw, state)
            self.lines.append(s)
            self.lits.append(lits)
            self.depth.append(depth)
            depth += s.count("{") - s.count("}")
        self.statics = [m.group(1) for m in re.finditer(r"^\s*using static (?:Xenvious\.)?GTA\.Offsets\.Editor((?:\.\w+)*)\s*;", text, re.M)]
        self.aliases = [m.group(1) for m in re.finditer(r"^\s*using (\w+) = (?:Xenvious\.)?GTA\.Offsets\.Editor\s*;", text, re.M)]
        self.shadow = self._shadow()
        self._structure()
        # Methods of this file that take an address as Func<long> and write it (SoloTestCard's
        # Field(() => ...mtnum)): a call with a lambda is a control, like CONTROL_BUILDERS.
        self.writing_builders = {
            name for (_, name, first, last, _, _) in self.methods
            if re.search(r"\(\s*(?:[^()]*,\s*)?Func<long>\s+\w+", self.lines[first])
            and any(WRITE_CALL.search(self.lines[j]) for j in range(first, last + 1))}

    def _structure(self):
        """Per line: the enclosing classes (outermost first) and the method it belongs to.
        self.methods holds (class, name, first line, last line, min args, max args)."""
        self.classes, self.meth, self.methods, self.returns_addr = [], [None] * len(self.lines), [], []
        member_depth = []  # depth of the innermost class's body, where its members are declared
        stack, pending, depth = [], None, 0
        for line in self.lines:
            self.classes.append(tuple(n for n, _ in stack))
            member_depth.append(stack[-1][1] if stack else None)
            m = CLASS_DECL.search(line)
            if m:
                pending = m.group(1)
            for ch in line:
                if ch == "{":
                    depth += 1
                    if pending:
                        stack.append((pending, depth)); pending = None
                elif ch == "}":
                    if stack and stack[-1][1] == depth:
                        stack.pop()
                    depth -= 1
        for j, line in enumerate(self.lines):
            md = member_depth[j]
            if md is None or self.depth[j] != md or self.meth[j] is not None or CLASS_DECL.search(line):
                continue
            m = METHOD_DECL.match(line)
            prop = False
            if not m or m.group(1) in NOT_METHOD:
                # A property with a body ({ get ...; set { ... } }): followed for its setter.
                m = PROP_DECL.match(line)
                nxt = self.lines[j + 1].strip() if j + 1 < len(self.lines) else ""
                if not m or m.group(1) in NOT_METHOD or NOT_PROP.search(line) or not ("{" in line[m.end(1):] or nxt.startswith("{")):
                    continue
                prop = True
            key = self.classes[j]
            end, seen_brace = j, "{" in line[m.end():]
            if not (line.rstrip().endswith(";") and not seen_brace):
                k = j + 1
                ended = False
                while k < len(self.lines):
                    t = self.lines[k].strip()
                    if self.depth[k] > md:
                        end = k
                    elif not seen_brace and t.startswith("{"):
                        seen_brace, end = True, k
                    elif not seen_brace and not ended:
                        # Parameters or an expression body that go on over more lines.
                        end = k
                        ended = t.endswith(";")
                        if ended:
                            break
                    else:
                        break
                    k += 1
            idx = len(self.methods)
            # Only a method that returns a number or a Global can hand out an address.
            # (A tuple counts: (long Field, long Stride) FlagField(...).)
            self.returns_addr.append(bool(re.search(r"\b(?:long|int|Global|IntPtr)\b", line[:m.start(1)])))
            if prop:
                lo = hi = -1  # marks a property: its uses are assignments, not calls
            else:
                lo, hi = _arity("\n".join(self.lines[j:min(end, j + 6) + 1]), m.end() - 1, params=True)
            self.methods.append((key[-1], m.group(1), j, end, lo, hi))
            for k in range(j, end + 1):
                self.meth[k] = idx

    def _shadow(self):
        """name -> lines where a parameter or local of that name hides a bare field or alias
        (int model in a method of a file with using static ...Editor)."""
        out = {}
        decl = re.compile(r"(?:\b(?:int|long|float|double|string|bool|uint|ulong|short|byte|object|var|out\s+var|out\s+int)"
                          r"|\b[A-Z]\w*(?:<[^<>]*>)?(?:\[\])?)\s+([A-Za-z_]\w*)\s*(?=[=;,)]|\bin\b)")
        for j, line in enumerate(self.lines):
            for m in decl.finditer(line):
                name, dj, lines = m.group(1), self.depth[j], {j}
                param = "(" in line[:m.start()]
                if param and line.rstrip().endswith(";"):
                    out.setdefault(name, set()).add(j)  # expression-bodied: the line itself
                    continue
                if param or not re.search(r"\b(?:private|public|protected|internal|static)\b", line[:m.start()]):
                    # A parameter (or foreach/using variable) lives in the block that follows;
                    # a local until its own block closes.
                    deeper = False
                    for k in range(j + 1, len(self.lines)):
                        if self.depth[k] > dj:
                            deeper = True
                        elif self.depth[k] < dj or (param and deeper):
                            break
                        lines.add(k)
                    out.setdefault(name, set()).update(lines)
        return out


def _resolve(chain, f, fields, at=None):
    """Field (name below GTA.Offsets.Editor) a dotted identifier chain names, or None."""
    parts = [p for p in re.split(r"\s*\.\s*", chain.replace("global::", "")) if p]
    cands = []
    for i in range(len(parts) - 1):
        if parts[i] == "Offsets" and parts[i + 1] == "Editor":
            cands.append(parts[i + 2:])
    if not cands and at is not None and at in f.shadow.get(parts[0], ()):
        return None
    if not cands:
        if parts[0] in f.aliases:
            cands.append(parts[1:])
        for st in f.statics:
            cands.append((st.strip(".").split(".") if st else []) + parts)
    for rest in cands:
        for k in range(len(rest), 0, -1):
            name = ".".join(rest[:k])
            if name in fields:
                return name
    return None


UI_ROWS = {"BitRow", "FlagRow", "LinkRow", "TeamChips", "Vec3", "IntBox", "Field", "Bits10"}
BIT_THIRD = {"BitRow", "SetBit", "Bit", "CopyBit"}  # (field, index, bit, ...)


def _ints(text):
    return [int(x) for x in re.findall(r"\d+", text)]


def _enclosing_call(before):
    """Name of the call whose open parenthesis encloses the end of `before`, or None."""
    depth = 0
    for k in range(len(before) - 1, -1, -1):
        c = before[k]
        if c in ")]}":
            depth += 1
        elif c in "([{":
            if depth == 0:
                if c != "(":
                    return None
                m = re.search(r"(\w+)\s*(?:<[^<>()]*>)?\s*$", before[:k])
                return m.group(1) if m else None
            depth -= 1
    return None


def _analyse(f, i, start, end, labels_bits):
    """(kind, bits) of the field named at f.lines[i][start:end]. bits holds the literal bit
    numbers written next to it, or "dyn" when the index there is computed."""
    line, lits = f.lines[i], f.lits[i]
    before, after = line[:start], line[end:]
    lam_at = re.search(r"\(\)\s*=>\s*$", before)
    lam = re.match(r"(\w+)$", _enclosing_call(before[:lam_at.start()]) or "") if lam_at else None
    tup = re.search(r"\(\s*(\w+)\s*,\s*\(\)\s*=>\s*$", before)
    call = re.search(r"\b(\w+)\s*\(\s*\(?\s*$", before)
    bitfirst = re.search(r"\b(?:checkbinary|writebinary\w*)\s*\(\s*([^,()]+?)\s*,\s*\(?\s*$", before)
    bits = []
    if bitfirst:
        bits = [int(bitfirst.group(1))] if bitfirst.group(1).isdigit() else ["dyn"]
    elif lam and lam.group(1) in CONTROL_BUILDERS | READ_BUILDERS:
        name = lam.group(1)
        m = re.match(r"\s*,\s*(\w+)\s*,", after)
        arr = re.match(r"\s*,\s*new\s*(?:int)?\s*\[\s*\]\s*\{([\d,\s]+)\}", after)
        if name == "Bit":
            # RuleOptions: the bit comes from rule_options.json under the option's label.
            bits = sorted(labels_bits.get(lits[0], [])) if lits else []
            bits = bits or ["dyn"]
        elif arr:
            bits = _ints(arr.group(1))
        elif name in ("B", "Doc") and m:
            bits = [int(m.group(1))] if m.group(1).isdigit() else ["dyn"]
        elif name in ("Teams", "Needs", "RuleBitSet"):
            bits = ["dyn"]
    elif tup:
        m = re.match(r"\s*,\s*(\d+)\s*\)", after)
        bits = [int(m.group(1))] if m else []
    elif call and call.group(1) in BIT_THIRD | {"TeamChips"}:
        arr = re.match(r"\s*,\s*[^,]+,\s*new\s*(?:int)?\s*\[\s*\]\s*\{([\d,\s]+)\}", after)
        m = re.match(r"\s*,\s*[^,]+,\s*([^,()]+)", after)
        if arr:
            bits = _ints(arr.group(1))
        elif m:
            bits = [int(m.group(1))] if m.group(1).strip().isdigit() else ["dyn"]
    else:
        bits = [int(x) for x in re.findall(r"\b1\s*<<\s*\(?\s*(\d+)", line)]
        if not bits and re.search(r"\b1\s*<<\s*[A-Za-z_(]", line):
            bits = ["dyn"]

    if lam and f.kind == "ui" and (lam.group(1) in CONTROL_BUILDERS or lam.group(1) in f.writing_builders):
        kind = "control"
    elif lam_at and f.kind == "ui" and re.search(r"\bnew\s+Option\s*\{.*\bField\s*=\s*\(\)\s*=>\s*$", before):
        # An option entry written out (new Option { ..., Field = () => ... }), as the builders make.
        kind = "control"
    elif lam and lam.group(1) in READ_BUILDERS:
        kind = "ui_read" if f.kind == "ui" else "read"
    elif tup and f.kind == "ui" and CTRL_NAME.fullmatch(tup.group(1)):
        kind = "control"
    elif call and call.group(1) in UI_ROWS and f.kind == "ui":
        kind = "control"
    elif WRITE_CALL.search(line):
        kind = {"ui": "ui_write", "bulk": "bulk_write", "helper": "helper_write"}[f.kind]
    elif READ_CALL.search(line) or re.search(r"\b(?:Bit|Int|Float)\s*\(", line):
        kind = "ui_read" if f.kind == "ui" else "read"
    else:
        kind = "ref"
    return kind, bits


def _alias_targets(rhs, resolve):
    """What an alias declaration's right side holds the address of: the expression's first
    name, or each branch of a ?: chain. A right side that reads a value is no alias."""
    rhs = rhs.strip().rstrip(";").strip()
    rhs = re.sub(r"^\(\)\s*=>\s*", "", rhs)
    g = re.match(r"new\s+Global\s*\(\s*\(?(.*)$", rhs)
    if g:
        if re.search(r"\)\s*\.\s*\w", rhs):
            return []
        rhs = g.group(1)
    if re.search(r"\b(?:Get|Read|checkbinary)\w*\s*[<(]", rhs):
        return []
    out = []
    # An array of fields (long[] scr = { Props.prpscr0_, Props.prpscr1_, ... }): scr[s] is each.
    arr = re.match(r"(?:new\s+long\s*\[\s*\]\s*)?\{(.*)\}?$", rhs)
    if arr:
        for m in CHAIN.finditer(arr.group(1)):
            lead = arr.group(1)[:m.start()].rstrip()
            if lead == "" or lead.endswith(","):
                r = resolve(m.group(0))
                if r:
                    out.append(r)
        return out
    for m in CHAIN.finditer(rhs):
        lead = rhs[:m.start()].rstrip()
        if lead in ("", "(") or re.fullmatch(r"\w+\s*\(", lead) or (lead.endswith(("?", ":")) and not lead.endswith("::")):
            r = resolve(m.group(0))
            if r:
                out.append(r)
    return out


KIND_TEXT = {"control": "control", "ui_write": "UI write", "ui_read": "UI read", "bulk_write": "bulk write",
             "helper_write": "helper write", "read": "read", "ref": "address use", "reflection": "control (by reflection)"}
KIND_RANK = {"control": 0, "reflection": 0, "ui_write": 1, "helper_write": 2, "bulk_write": 3, "ui_read": 4, "read": 5, "ref": 6}
UI_KINDS = {"control", "ui_write", "reflection"}


def _what(kind, bits, line, lits, via):
    parts = [KIND_TEXT[kind]]
    nb = [b for b in bits if b != "dyn"]
    if nb:
        parts.append("bit " + ",".join(str(b) for b in nb))
    elif "dyn" in bits:
        parts.append("computed bit")
    if kind == "control" and lits:
        parts.append("'" + (lits[1] if len(lits) > 1 else lits[0])[:60] + "'")
    else:
        c = CTRL_NAME.search(line)
        if c:
            parts.append(c.group(1))
    if via:
        parts.append("via " + via)
    return " ".join(parts)


def _targets(src, ini, fields):
    """OFFSET_* key -> fields of GTA.Offsets.Editor it is copied into, and notes."""
    loader = (src / "Helper Classes" / "OffsetLoader.cs").read_text(encoding="utf-8-sig")
    targets = {}
    for m in LOADER.finditer(loader):
        targets.setdefault("OFFSET_" + m.group(2), []).append(m.group(1))
    # RulePreset[key] = d.OFFSETS.Get("rp_" + key) runs over RulePresets' key arrays.
    presets = src / "Creator Classes" / "RulePresets.cs"
    if presets.exists():
        for arr in re.finditer(r"(?:RuleArrayKeys|TeamKeys)\s*=\s*\{([^}]*)\}", presets.read_text(encoding="utf-8-sig")):
            for k in re.findall(r'"(\w+)"', arr.group(1)):
                targets.setdefault("OFFSET_rp_" + k, []).append('RulePreset["%s"]' % k)
    out, notes = {}, {}
    for key in ini:
        tg = targets.get(key)
        if not tg:
            bare = key[len("OFFSET_"):]
            tg = sorted(fl for fl in fields if fl.split(".")[-1] == bare)
            notes[key] = ("not copied by OffsetLoader; " + ", ".join(tg) + " stays 0") if tg else "not copied by OffsetLoader"
        out[key] = sorted(set(tg))
    return out, notes


def _scan_file(f, plain, preset_fields, labels_bits, add):
    resolve = lambda chain, i=None: _resolve(chain, f, plain, i)
    aliases = []  # (name, field, line, depth the alias lives in; None = whole file)

    def learn(i, field_of):
        d = DECL.match(f.lines[i])
        a = None if d else re.match(r"^\s*(\w+)\s*=\s*([^=].*)$", f.lines[i])
        if d and d.group(2) not in plain:
            member = bool(d.group(1).strip()) or d.group(3) == "=>"
            scope = None if member else f.depth[i]
            name, rhs = d.group(2), d.group(4)
            # A ?: chain over several lines (long field = a ? X\n : b ? Y : 0;): read to the ';'.
            j = i
            while not rhs.rstrip().endswith((";", "{", "}")) and j + 1 < len(f.lines) and j < i + 6:
                j += 1
                rhs += " " + f.lines[j].strip()
        elif a and a.group(1) not in plain:
            # Assigned in a switch or if (spwn = ...Vehicle.spwn4;): valid in the enclosing block.
            name, rhs, scope = a.group(1), a.group(2), f.depth[i] - 1
        else:
            return
        for field in _alias_targets(rhs, field_of):
            if not any(x[0] == name and x[1] == field and x[2] == i for x in aliases):
                aliases.append((name, field, i, scope))

    for i, line in enumerate(f.lines):
        for m in CHAIN.finditer(line):
            field = resolve(m.group(0), i)
            if field:
                kind, bits = _analyse(f, i, m.start(), m.end(), labels_bits)
                add(field, kind, bits, f, i)
        learn(i, resolve)
        # Rule presets: RulePreset["key"] / O["key"]. RulePresets itself fills a new rule from its
        # key arrays (At(key, ...) in loops): every key it names is a bulk write.
        presets_file = f.rel.endswith("Creator Classes/RulePresets.cs")
        if presets_file or "RulePreset" in line or re.search(r"\bO\s*\[", line):
            for lit in f.lits[i]:
                t = 'RulePreset["%s"]' % lit
                if t in preset_fields:
                    add(t, "bulk_write" if presets_file else _analyse(f, i, 0, 0, labels_bits)[0], [], f, i)
        # Reflection: typeof(GTA.Offsets.Editor).GetField("menubs" + n).
        g = re.search(r"typeof\(\s*(?:Xenvious\.)?GTA\.Offsets\.Editor((?:\.\w+)*)\s*\)\s*\.GetField\(", line)
        if g:
            prefix = g.group(1).strip(".")
            for lit in f.lits[i]:
                for fl in plain:
                    name = fl[len(prefix) + 1:] if prefix and fl.startswith(prefix + ".") else (None if prefix else fl)
                    if name and re.fullmatch(re.escape(lit) + r"\d*", name):
                        add(fl, "reflection" if f.kind == "ui" else "ref", ["dyn"], f, i)

    # Uses through aliases; later rounds follow aliases of aliases (long a = V5 + i * Next;
    # long[] scr = { Props.prpscr0_, ... } then long f = scr[s]).
    # A member alias may be written with its class in front (F.prpSlVc for a property of a
    # nested class F); members other files can reach are returned for the cross-file pass.
    done, shared = set(), []
    for _ in range(3):
        current = [x for x in aliases if (x[0], x[1], x[2]) not in done]
        if not current:
            break
        for name, field, at, scope in current:
            done.add((name, field, at))
            cls = f.classes[at][-1] if scope is None and f.classes[at] else None
            qual = r"(?:(" + re.escape(cls) + r")\s*\.\s*)?" if cls else "()"
            pat = re.compile(r"(?<![\w.])" + qual + re.escape(name) + r"\b(?!\s*\()")
            if cls and re.search(r"\b(?:public|internal)\b", f.lines[at]):
                shared.append((cls, name, field))
            for i in range(at + 1 if scope is not None else 0, len(f.lines)):
                if scope is not None and f.depth[i] < scope:
                    break
                line = f.lines[i]
                if i == at:
                    continue
                for m in pat.finditer(line):
                    if not m.group(1) and scope is None and i in f.shadow.get(name, ()):
                        continue
                    if re.match(r"\s*=[^=]", line[m.end():]):
                        continue
                    kind, bits = _analyse(f, i, m.start(), m.end(), labels_bits)
                    add(field, kind, bits, f, i, via=(m.group(1) + "." if m.group(1) else "") + name)
                    learn(i, lambda chain, n=name, fl=field, q=cls: fl if (
                        chain.split(".")[0].strip() == n or re.sub(r"\s", "", chain) == "%s.%s" % (q, n)) else None)
    return shared


def _shared_alias_uses(files, shared, labels_bits, add):
    """Uses of public member aliases from other files, written Class.name."""
    for rel, cls, name, field in shared:
        pat = re.compile(r"(?<![\w.])" + re.escape(cls) + r"\s*\.\s*" + re.escape(name) + r"\b(?!\s*\()")
        for f in files:
            if f.rel == rel:
                continue
            for i, line in enumerate(f.lines):
                if name in line:
                    for m in pat.finditer(line):
                        kind, bits = _analyse(f, i, m.start(), m.end(), labels_bits)
                        add(field, kind, bits, f, i, via=cls + "." + name)


WRITE_KINDS = {"control", "reflection", "ui_write", "helper_write", "bulk_write"}


def _call_sites(files):
    """name -> [(file, line, start, end, qualifier, argument count)] of every call in the code.
    start includes the qualifier, end is past the closing parenthesis (or the line's end)."""
    out = {}
    for f in files:
        for i, line in enumerate(f.lines):
            for m in CALL.finditer(line):
                name = m.group(1)
                if name in NOT_METHOD:
                    continue
                k = f.meth[i]
                if k is not None and f.methods[k][2] == i and f.methods[k][1] == name and METHOD_DECL.match(line):
                    continue  # the declaration itself
                q = re.search(r"(\w+)\s*\.\s*$", line[:m.start()])
                qual = q.group(1) if q else ("?" if re.search(r"\.\s*$", line[:m.start()]) else None)
                argc = _arity(line, m.end() - 1)
                close = _close_paren(line, m.end() - 1)
                out.setdefault(name, []).append((f, i, q.start() if q else m.start(), close,
                                                 qual, None if argc[1] == float("inf") else argc[0]))
            # Assignments to a property (RaceCheckpoints.RandomTransform = v): argument count -1.
            for m in ASSIGN.finditer(line):
                out.setdefault(m.group(2), []).append((f, i, m.start(), len(line), m.group(1), -1))
    return out


def _close_paren(line, open_at):
    depth = 0
    for k in range(open_at, len(line)):
        if line[k] in "([{":
            depth += 1
        elif line[k] in ")]}":
            depth -= 1
            if depth == 0:
                return k + 1
    return len(line)


# A helper method that names more fields than this (strides and counts not counted) is a bulk
# operation (delete, duplicate, copy a team, sync rule members): calling it is no control for
# each of its fields. Selectors (TextBase, PosField, BitsetField) and setters stay below it.
NARROW = 6
# Methods up to this many lines count as writing a field they only name as an address when they
# write at all (SetPos: long f = PosField(...); SetFloat(f, ...)). Longer ones need a real write.
SMALL_METHOD = 15
STRIDE = re.compile(r"(?:^|[._])(?:NEXT|number)$|_NEXT")
# Helper methods that add, delete, copy, clear, load or rebuild whole entries by their name:
# the button that calls them is no control for the fields they write (same idea as BULK_FILE).
BULK_METHOD = re.compile(r"^(?:Add|Remove|Delete|Duplicate|Insert|Clear|Copy|Move|Swap|Sync|Reset|Fill|Load|Scan|"
                         r"Request|Read|Tick|Start|Restore|Import|Export|Clone|Apply|Fix|OnEntity)(?:[A-Z_\d]|$)")


# A branch that picks one field: case 1: return X; / Kind.A => X, / a ? X : Y.
SELECTOR = re.compile(r"^\s*case\b.*:\s*return\b|^\s*[\w.]+\s*=>\s*[^;]*,\s*$|^\s*_\s*=>|\?[^:;]*:")


def _width(fields):
    """Fields a method writes or reads at once. The fields of a selector (TextBase,
    ZoneTypeSettings.Address: one field per call, picked by a switch or ?:) count as one."""
    plain = [fl for fl in fields if not STRIDE.search(fl)]
    sel = [fl for fl in plain if fields[fl].get("sel")]
    return len(plain) - len(sel) + (1 if sel else 0)


def _trace_calls(files, carriers, labels_bits, add):
    """Uses through helper methods (Creator Classes and other non-UI, non-bulk files): each
    call of a method that names a field (or calls one that does) is a use of that field,
    judged at the call site, so a control that calls Rules.SetText(TextKind.Second, ...)
    writes txt1 through TextBase. A method writes a field when a use of it there is a write,
    or the field is only used as an address in a method whose body has a Set/Write/... call.
    Only narrow methods (NARROW) that are not bulk by name (BULK_METHOD) pass their fields on. Only static-style calls are followed:
    Class.Method(...) or a bare call from the same class (also another part of a partial
    class), with a fitting argument count."""
    calls = _call_sites(files)
    by_rel = {f.rel: f for f in files}

    def body_writes(rel, idx):
        """A Set/Write/... call in a small method (see add())."""
        f = by_rel[rel]
        _, _, first, last, _, _ = f.methods[idx]
        return last - first < SMALL_METHOD and any(WRITE_CALL.search(f.lines[j]) for j in range(first, last + 1))

    site_cache = {}

    def sites(c):
        """Call sites of method c with the kind _analyse gives them."""
        if c not in site_cache:
            rel, idx = c
            cls, name, _, _, lo, hi = by_rel[rel].methods[idx]
            out = []
            for (g, i, start, end, qual, argc) in calls.get(name, ()):
                if qual not in (None, "this", cls) or (qual in (None, "this") and cls not in g.classes[i]):
                    continue
                if (argc == -1) != (lo == -1):
                    continue  # a property is only followed to assignments, a method to calls
                if argc is not None and argc != -1 and not lo <= argc <= hi:
                    continue
                if g.rel == rel and g.meth[i] == idx:
                    continue  # recursion
                out.append((g, i) + _analyse(g, i, start, end, labels_bits))
            site_cache[c] = out
        return site_cache[c]

    # Fields per method: its own plus those of the narrow methods it calls. A method can turn
    # wide on the way and then stops passing fields on, so this is iterated, not grown.
    def passes(c, fs):
        return _width(fs) <= NARROW and not BULK_METHOD.match(by_rel[c[0]].methods[c[1]][1])

    def passed(c, fs):
        """Fields a method hands to its callers. A page method hands out addresses
        (InventoryView.TriggerRule) and writes it makes through other methods
        (RuleOptions.SetFlag -> FlagArray); writes it makes itself already count there."""
        f = by_rel[c[0]]
        if f.kind == "helper":
            return list(fs.items())
        _, _, first, last, _, _ = f.methods[c[1]]
        small = last - first < SMALL_METHOD  # a setter, not a page builder
        return [(fl, info) for fl, info in fs.items() if info["addr"] or small and info["write"] and not info.get("direct_write")]

    for c, fs in carriers.items():
        for info in fs.values():
            if info.pop("decl", False) and not info.get("other"):
                info["addr"], info["write"] = by_rel[c[0]].returns_addr[c[1]], info["write"] or body_writes(*c)
            info.pop("other", None)

    sets = {c: {fl: dict(info, bits=set(info["bits"])) for fl, info in fs.items()} for c, fs in carriers.items()}
    for _ in range(10):
        new = {c: {fl: dict(info, bits=set(info["bits"])) for fl, info in fs.items()} for c, fs in carriers.items()}
        for c, fs in sets.items():
            if not passes(c, fs):
                continue
            for g, i, kind0, _ in sites(c):
                if g.kind == "bulk" or g.meth[i] is None:
                    continue
                caller = (g.rel, g.meth[i])
                prop = by_rel[c[0]].methods[c[1]][4] == -1
                for fl, info in passed(c, fs):
                    if prop and not info["write"]:
                        continue
                    to = new.setdefault(caller, {}).setdefault(fl, {"write": False, "addr": False, "bits": set()})
                    to["write"] = to["write"] or info["write"] or info["addr"] and (
                        kind0 in WRITE_KINDS or kind0 == "ref" and body_writes(*caller))
                    to["addr"] = to["addr"] or info["addr"] and kind0 == "ref" and g.returns_addr[g.meth[i]]
                    to["bits"] |= info["bits"]
                    if info.get("sel"):
                        to["sel"] = True  # still one field of the selector per call
        if new == sets:
            break
        sets = new

    for c, fs in sets.items():
        if not passes(c, fs):
            continue
        cls, name = by_rel[c[0]].methods[c[1]][:2]
        prop = by_rel[c[0]].methods[c[1]][4] == -1
        for g, i, kind0, bits0 in sites(c):
            for fl, info in passed(c, fs):
                if prop and not info["write"]:
                    continue  # an assignment only writes what the setter writes
                bits = sorted(info["bits"], key=str)
                if kind0 == "control" and (info["write"] or info["addr"]):
                    kind, bits = kind0, bits0 or bits
                elif info["write"]:
                    kind = {"ui": "ui_write", "bulk": "bulk_write", "helper": "helper_write"}[g.kind]
                elif info["addr"]:
                    # The method hands out the address; the call site decides. A small method that
                    # keeps it in a local (long at = At(s);) and writes counts as writing it.
                    kind = kind0
                    if kind0 == "ref" and g.meth[i] is not None and body_writes(g.rel, g.meth[i]):
                        kind = {"ui": "ui_write", "bulk": "bulk_write", "helper": "helper_write"}[g.kind]
                else:
                    kind = "ui_read" if g.kind == "ui" else "read"
                add(fl, kind, bits, g, i, via=cls + "." + name)


def collect(repo_root):
    """Status of every OFFSET_* key in the Legacy and Enhanced offsets.ini (union)."""
    repo = pathlib.Path(repo_root)
    src = repo / "Xenvious"
    ini = {}
    for ed in ("legacy", "enhanced"):
        p = src / "OfflineData" / ed / "offsets.ini"
        if p.exists():
            for k, v in _ini(p).items():
                ini.setdefault(k, v)
    fields = _gta_fields((src / "GTA.cs").read_text(encoding="utf-8-sig"))
    targets, notes = _targets(src, ini, fields)
    used = {t for tg in targets.values() for t in tg}
    plain = {t for t in used if "[" not in t}
    preset_fields = used - plain
    labels_bits = _rule_option_bits(repo)

    occ = {}  # field -> [(kind, bits, file, line, what)]
    # (file, method index) -> {field: {"write": bool, "bits": set}}: methods that name a field.
    # Bulk files are left out: a button that starts a copy or a map rebuild is no control for
    # the fields the copy writes.
    carriers = {}
    tracing = False

    def add(field, kind, bits, f, i, via=None):
        occ.setdefault(field, []).append((kind, bits, f.rel, i + 1, _what(kind, bits, f.lines[i], f.lits[i], via)))
        k = f.meth[i]
        if k is not None and f.kind != "bulk" and not tracing:
            info = carriers.setdefault((f.rel, k), {}).setdefault(field, {"write": False, "addr": False, "bits": set()})
            if kind == "ref" and (DECL.match(f.lines[i]) or re.match(r"^\s*\w+\s*=(?![=>])", f.lines[i])):
                # A local that holds the address: its own uses (via the alias) decide. When it is no
                # alias _scan_file follows (long at = At(field, i)), _trace_calls falls back.
                info["decl"] = True
                return
            info["other"] = True
            info["direct_write"] = info.get("direct_write") or kind in WRITE_KINDS
            if SELECTOR.search(f.lines[i]):
                info["sel"] = True
            _, _, first, last, _, _ = f.methods[k]
            # The body rule is for small setters; long page methods write many things.
            info["write"] = info["write"] or kind in WRITE_KINDS or (
                kind == "ref" and last - first < SMALL_METHOD and any(WRITE_CALL.search(f.lines[j]) for j in range(first, last + 1)))
            # Named as a bare address (returned or passed on), not read: a caller may write it.
            info["addr"] = info["addr"] or kind == "ref" and f.returns_addr[k]
            info["bits"].update(bits)

    # GTA.cs is scanned too (its methods use some offsets); its declarations name the fields bare,
    # which does not resolve there.
    skip = {"Xenvious/Helper Classes/OffsetLoader.cs"}
    files, shared = [], []
    for path in sorted(src.rglob("*.cs")):
        rel = path.relative_to(repo).as_posix()
        if rel in skip or any(p in rel for p in ("/Generated/", "/JSON/", "/obj/", "/bin/")):
            continue
        f = _File(rel, path.read_text(encoding="utf-8-sig", errors="replace"))
        files.append(f)
        shared += [(rel,) + x for x in _scan_file(f, plain, preset_fields, labels_bits, add)]
    _shared_alias_uses(files, shared, labels_bits, add)
    tracing = True  # _trace_calls keeps its own field sets per method from here on
    _trace_calls(files, carriers, labels_bits, add)

    game_bits = _facts_bits(repo)
    result = {}
    for key in sorted(ini):
        # One line can name a field twice (address and alias): one use per file, line and kind.
        seen, uses = set(), []
        for u in sorted((u for t in targets[key] for u in occ.get(t, [])), key=lambda u: (KIND_RANK[u[0]], u[2], u[3])):
            if (u[2], u[3], u[0]) not in seen:
                seen.add((u[2], u[3], u[0]))
                uses.append(u)
        kinds = {u[0] for u in uses}
        status = "has" if kinds & UI_KINDS else "part" if kinds else "miss"
        bits, dyn_ui = {}, False
        for kind, bl, *_ in uses:
            for b in bl:
                if b == "dyn":
                    dyn_ui = dyn_ui or kind in UI_KINDS
                elif bits.get(str(b)) != "has":
                    bits[str(b)] = "has" if kind in UI_KINDS else "part"
        whole_ui = any(u[0] in UI_KINDS and not u[1] for u in uses)
        gb = game_bits.get(key, set())
        if gb and status != "miss":
            # Bits the game reads with no switch of their own: "part" when a UI writes the whole
            # value (raw number box) or computes the bit index, else "miss".
            for b in gb:
                bits.setdefault(str(b), "part" if dyn_ui or whole_ui else "miss")
            # Written only through bit switches, and the game reads bits without one: partly covered.
            if status == "has" and not dyn_ui and not whole_ui and any(bits[str(b)] != "has" for b in gb):
                status = "part"
        res = {
            "status": status,
            "fields": targets[key],
            "uses": [{"file": u[2], "line": u[3], "what": u[4]} for u in uses[:25]],
            "uses_total": len(uses),
            "bits": dict(sorted(bits.items(), key=lambda kv: int(kv[0]))),
        }
        if key in notes:
            res["note"] = notes[key]
        result[key] = res
    return result


if __name__ == "__main__":
    root = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).resolve().parents[2]
    data = collect(root)
    counts = {}
    for v in data.values():
        counts[v["status"]] = counts.get(v["status"], 0) + 1
    print(json.dumps({"offsets": len(data), "status": counts}, indent=1))
