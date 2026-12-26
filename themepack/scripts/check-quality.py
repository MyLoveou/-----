#!/usr/bin/env python3
"""ThemePack code-quality gate (pure stdlib, heuristic).

Rules enforced (see docs/CODE_STYLE.md):
  1. every C# method/constructor/local function and C++ function is <= 50 physical lines
     (signature line through closing brace, inclusive; conservative).
  2. C# class-level fields/properties/constants/methods/constructors carry an XML doc
     comment immediately before (attributes/blank lines allowed in between).
  3. each C# source file under src/ has at most one top-level type (partial files each one).
  4. constants live in a Constants/ directory: no C# const (or primitive/array/TimeSpan static readonly)
     outside a Constants folder, and no C++ constexpr outside Constants/.
Usage: python scripts/check-quality.py [--json]
Exit: 0 clean, 1 violations, 2 usage.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCAN_ROOTS = [ROOT / "src", ROOT / "tests"]
SKIP_PARTS = {"bin", "obj", "artifacts", ".tools", "evidence"}
MAX_LINES = 50

ACCESS = r"(?:public|private|protected|internal|static|async|virtual|override|sealed|new|partial|extern|unsafe|abstract|readonly|required|file)"
TYPE_TOKEN = r"[A-Za-z_][\w<>?,.\[\]]*"
CS_METHOD_RE = re.compile(
    r"^(?P<indent>\s*)(?:(?:" + ACCESS + r")\s+)*"
    r"(?P<ret>(?:" + TYPE_TOKEN + r"\s+)+)"
    r"(?P<name>[A-Za-z_]\w*)\s*(?:<[^(){};]*>)?\s*\("
)
CS_CTOR_RE = re.compile(
    r"^(?P<indent>\s*)(?:(?:" + ACCESS + r")\s+)*(?P<name>[A-Z][A-Za-z_]\w*)\s*\("
)
CS_FIELD_RE = re.compile(
    r"^(?P<indent>\s*)(?:(?:" + ACCESS + r")\s+)*"
    r"(?P<type>[A-Za-z_][\w<>?,.\[\]() ]*?)\s+(?P<name>[A-Za-z_]\w*)\s*(?:=|;|\{)"
)
SKIP_WORDS = {
    "if", "for", "foreach", "while", "switch", "catch", "using", "lock", "fixed", "checked", "unchecked",
    "when", "else", "do", "return", "throw", "await", "new", "typeof", "nameof", "sizeof", "stackalloc",
    "class", "struct", "record", "enum", "interface", "namespace", "delegate", "event", "var",
}
STMT_START = ("return ", "throw ", "await ", "new ", "using ", "lock ", "if ", "if(", "for ", "for(", "foreach ", "while ", "switch ", "catch ", "else", "do ", "var ", "yield ", "break", "continue", "case ", "default:", "}", "{")
TYPE_DECL_RE = re.compile(
    r"^(?:public|internal|private|protected|file|static|sealed|abstract|partial|readonly|ref|record|struct|class|enum|interface)\b[^\n;]*\b(?:class|record|struct|enum|interface)\s+([A-Za-z_]\w*)"
)
TYPE_KEYWORDS = (" class ", " record ", " struct ", " enum ", " interface ")


def strip_for_scan(line: str) -> str:
    """Blank out comments and string/char literals; return code text (for brace/paren counting)."""
    out = []
    i = 0
    n = len(line)
    in_str = None
    in_char = False
    while i < n:
        c = line[i]
        if in_char:
            if c == "\\" and i + 1 < n:
                i += 2
                continue
            if c == "'":
                in_char = False
            i += 1
            continue
        if in_str is not None:
            if c == "\\" and i + 1 < n:
                i += 2
                continue
            if c == in_str:
                in_str = None
            i += 1
            continue
        if c == "'" and i + 2 < n and line[i + 2] == "'":
            in_char = True
            i += 1
            continue
        if c == '"':
            in_str = c
            i += 1
            continue
        if c == "/" and i + 1 < n and line[i + 1] == "/":
            break
        out.append(c)
        i += 1
    return "".join(out)


def scan_files(suffixes: tuple[str, ...]) -> list[Path]:
    files = []
    for base in SCAN_ROOTS:
        if not base.exists():
            continue
        for p in base.rglob("*"):
            if p.is_file() and p.suffix in suffixes and not any(part in SKIP_PARTS for part in p.parts):
                files.append(p)
    return sorted(files)


def paren_balance(s: str) -> int:
    return s.count("(") - s.count(")")


def cs_method_candidate(code: str) -> str | None:
    """Return method/ctor/local-function name if the line looks like a C# definition (not a call/statement)."""
    trimmed = code.strip()
    if not trimmed or trimmed.startswith(("//", "*", "/*", "#")):
        return None
    if any(trimmed.startswith(k) for k in STMT_START):
        return None
    if any(k in trimmed for k in TYPE_KEYWORDS):
        return None
    if "=" in code.split("(", 1)[0] and "=>" not in code:
        return None
    m = CS_METHOD_RE.match(code)
    if m:
        name = m.group("name")
        prefix = code[: m.start("name")].strip()
        if name in SKIP_WORDS or "." in prefix or "=" in prefix:
            return None
        # exclude call statements such as `SomeType SomeCall(...)` aren't statements; require declaration context later
        return name
    m = CS_CTOR_RE.match(code)
    if m:
        name = m.group("name")
        prefix = code[: m.start("name")]
        if not re.search(r"(?:public|private|protected|internal|static)\s+$", prefix):
            return None
        return name
    return None


def cs_function_spans(path: Path) -> list[tuple[str, int, int]]:
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    n = len(lines)
    funcs = []
    i = 0
    while i < n:
        code = strip_for_scan(lines[i])
        name = cs_method_candidate(code)
        if not name:
            i += 1
            continue
        # Scan signature continuation until `{`, `=>` or `;` at paren depth 0.
        depth = 0
        found = None
        j = i
        while j < n and j <= i + 35:
            c = strip_for_scan(lines[j])
            start_k = 0
            for k, ch in enumerate(c):
                if ch == "(":
                    depth += 1
                elif ch == ")":
                    depth -= 1
                elif depth == 0 and ch == "{":
                    found = ("brace", j, k)
                    break
                elif depth == 0 and ch == ";" and "=>" not in c[:k]:
                    found = ("decl", j, k)
                    break
                elif depth == 0 and c[k:k + 2] == "=>":
                    found = ("expr", j, k)
                    break
            if found:
                break
            j += 1
        if not found or found[0] == "decl":
            i += 1
            continue
        kind, j, k = found
        if kind == "expr":
            depth = 0
            endline = None
            e = j
            while e < n and e <= j + 60:
                c = strip_for_scan(lines[e])
                start_k = k + 2 if e == j else 0
                for ch in c[start_k:]:
                    if ch in "([{":
                        depth += 1
                    elif ch in ")]}":
                        depth -= 1
                    elif ch == ";" and depth <= 0:
                        endline = e
                        break
                if endline is not None:
                    break
                e += 1
            if endline is None:
                endline = j
            funcs.append((name, i + 1, endline + 1))
            i = endline + 1
            continue
        depth = 0
        endline = None
        e = j
        while e < n and e <= i + 700:
            c = strip_for_scan(lines[e])
            start_k = k if e == j else 0
            for ch in c[start_k:]:
                if ch == "{":
                    depth += 1
                elif ch == "}":
                    depth -= 1
                    if depth == 0:
                        endline = e
                        break
            if endline is not None:
                break
            e += 1
        if endline is None:
            i = j + 1
            continue
        funcs.append((name, i + 1, endline + 1))
        i = endline + 1
    return funcs


def cpp_function_spans(path: Path) -> list[tuple[str, int, int]]:
    """Detect C++ free/member function definitions at column 0 (this codebase style)."""
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    n = len(lines)
    funcs = []
    i = 0
    skip_starts = ("if", "for", "while", "switch", "catch", "else", "return", "sizeof", "static_assert", "using", "typedef", "struct", "class", "enum", "namespace", "template", "auto ", "try", "do ")
    while i < n:
        raw = lines[i]
        if raw[:1] in (" ", "\t", "#", "/", "*", "}", "{") or not raw.strip():
            i += 1
            continue
        code = strip_for_scan(raw)
        stripped = code.strip()
        if "(" not in code or "{" not in code and not stripped.endswith(")"):
            i += 1
            continue
        if any(stripped.startswith(k) for k in skip_starts) or any(k in stripped for k in (" class ", " struct ", " enum ", "namespace ", "= ")) or "[" in stripped.split("(", 1)[0]:
            i += 1
            continue
        before = code.split("(", 1)[0]
        m = re.search(r"([A-Za-z_~]\w*)\s*(?:<[^<>]*>)?\s*$", before)
        if not m:
            i += 1
            continue
        name = m.group(1)
        if name in ("if", "for", "while", "switch", "catch", "return", "sizeof", "static_assert"):
            i += 1
            continue
        # Find first `{` after the parameter list, at paren depth 0 (same line or following).
        j = i
        depth = 0
        brace_line = None
        brace_col = None
        while j < n and j <= i + 30:
            c = strip_for_scan(lines[j])
            for k, ch in enumerate(c):
                if ch == "(":
                    depth += 1
                elif ch == ")":
                    depth -= 1
                elif depth == 0 and ch == "{":
                    brace_line, brace_col = j, k
                    break
                elif depth == 0 and ch == ";":
                    break
            if brace_line is not None:
                break
            j += 1
        if brace_line is None:
            i += 1
            continue
        depth = 0
        endline = None
        e = brace_line
        while e < n and e <= i + 700:
            c = strip_for_scan(lines[e])
            start_k = brace_col if e == brace_line else 0
            for ch in c[start_k:]:
                if ch == "{":
                    depth += 1
                elif ch == "}":
                    depth -= 1
                    if depth == 0:
                        endline = e
                        break
            if endline is not None:
                break
            e += 1
        if endline is None:
            i = j + 1
            continue
        funcs.append((name, i + 1, endline + 1))
        i = endline + 1
    return funcs


def cs_member_comment_violations(path: Path) -> list[dict]:
    """Heuristic doc-comment check for class-level (and nested-class) fields/properties/methods/ctors."""
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    out = []
    brace_depth = 0
    paren_depth = 0
    for idx, raw in enumerate(lines):
        code = strip_for_scan(raw)
        start_brace, start_paren = brace_depth, paren_depth
        brace_depth += code.count("{") - code.count("}")
        paren_depth = max(0, paren_depth + paren_balance(code))
        stripped = raw.strip()
        if not stripped or stripped.startswith(("//", "#", "[", "}", "{", "case ", "default:")):
            continue
        # only members of top-level types (class/struct/record): namespace depth 0, type body depth 1
        if start_brace != 1 or start_paren != 0:
            continue
        is_method = cs_method_candidate(code) is not None
        is_field = False
        m = CS_FIELD_RE.match(raw)
        if m and not is_method:
            t = m.group("type").strip().split()[0] if m.group("type").strip() else ""
            if t not in ("var", "return", "throw", "await", "new", "using", "namespace", "class", "struct", "record", "enum", "interface", "event", "delegate", "get", "set", "init", "add", "remove", "where"):
                is_field = True
        if not (is_method or is_field):
            continue
        k = idx - 1
        while k >= 0 and (not lines[k].strip() or lines[k].strip().startswith("[")):
            k -= 1
        if k < 0 or not lines[k].lstrip().startswith("///"):
            out.append({"line": idx + 1, "kind": "method/ctor" if is_method else "field/property", "text": stripped[:120]})
    return out


CS_SIMPLE_RW_RE = re.compile(
    r"\bstatic\s+readonly\s+(?P<type>[A-Za-z_][\w<>?,.\[\]]*)\s+(?P<name>[A-Za-z_]\w*)\s*="
)
CS_SIMPLE_TYPES = {"string", "bool", "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "decimal", "char", "TimeSpan"}


def constant_violations(path: Path) -> list[dict]:
    """Flag constants defined outside a Constants/ directory (C# const / simple static readonly; C++ constexpr)."""
    if "Constants" in path.parts:
        return []
    out = []
    for idx, raw in enumerate(path.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
        code = strip_for_scan(raw)
        stripped = code.strip()
        if not stripped or stripped.startswith(("//", "/*", "*", "#")):
            continue
        if path.suffix == ".cs":
            if re.search(r"\bconst\b", code):
                out.append({"file": rel_path(path), "line": idx, "kind": "C# const", "text": stripped[:120]})
                continue
            m = CS_SIMPLE_RW_RE.search(code)
            if m:
                typ = m.group("type").strip()
                if typ in CS_SIMPLE_TYPES or typ.endswith("[]"):
                    out.append({"file": rel_path(path), "line": idx, "kind": "C# static readonly constant", "text": stripped[:120]})
        elif path.suffix in (".cpp", ".h", ".hpp") and re.search(r"\bconstexpr\b", code):
            out.append({"file": rel_path(path), "line": idx, "kind": "C++ constexpr", "text": stripped[:120]})
    return out


def rel_path(path: Path) -> str:
    """Return a stable repository-relative path string."""
    return path.relative_to(ROOT).as_posix()


def top_level_types(path: Path) -> list[str]:
    names = []
    for raw in path.read_text(encoding="utf-8", errors="replace").splitlines():
        if raw and not raw[0].isspace():
            m = TYPE_DECL_RE.match(raw)
            if m and not raw.lstrip().startswith(("//", "/*", "*")):
                names.append(m.group(1))
    return names


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--json", action="store_true")
    args = ap.parse_args()
    long_funcs, comment_missing, type_files, constant_bad = [], [], [], []
    cs_files = scan_files((".cs",))
    cpp_files = scan_files((".cpp", ".h", ".hpp"))
    for f in cs_files:
        rel = f.relative_to(ROOT).as_posix()
        for name, start, end in cs_function_spans(f):
            span = end - start + 1
            if span > MAX_LINES:
                long_funcs.append({"file": rel, "name": name, "start": start, "end": end, "lines": span})
        for v in cs_member_comment_violations(f):
            comment_missing.append({"file": rel, **v})
        constant_bad.extend(constant_violations(f))
        if rel.startswith("src/"):
            names = top_level_types(f)
            if len(names) > 1:
                type_files.append({"file": rel, "types": names})
    for f in cpp_files:
        rel = f.relative_to(ROOT).as_posix()
        for name, start, end in cpp_function_spans(f):
            span = end - start + 1
            if span > MAX_LINES:
                long_funcs.append({"file": rel, "name": name, "start": start, "end": end, "lines": span})
        constant_bad.extend(constant_violations(f))
    report = {
        "root": str(ROOT), "maxLines": MAX_LINES,
        "counts": {"csFiles": len(cs_files), "cppFiles": len(cpp_files), "longFunctions": len(long_funcs), "commentViolations": len(comment_missing), "multiTypeFiles": len(type_files), "constantViolations": len(constant_bad)},
        "longFunctions": long_funcs, "commentViolations": comment_missing, "multiTypeFiles": type_files, "constantViolations": constant_bad,
    }
    if args.json:
        print(json.dumps(report, ensure_ascii=False, indent=2))
    else:
        print(f"quality: {len(cs_files)} C# files, {len(cpp_files)} C++ files")
        print(f"  >{MAX_LINES}-line functions: {len(long_funcs)}")
        for it in long_funcs:
            print(f"    {it['file']}:{it['start']}-{it['end']} {it['name']} ({it['lines']} lines)")
        print(f"  C# missing-doc (heuristic): {len(comment_missing)}")
        for it in comment_missing[:80]:
            print(f"    {it['file']}:{it['line']} [{it['kind']}] {it['text']}")
        if len(comment_missing) > 80:
            print(f"    ... {len(comment_missing) - 80} more")
        print(f"  src C# files with >1 top-level type: {len(type_files)}")
        for it in type_files:
            print(f"    {it['file']}: {', '.join(it['types'])}")
        print(f"  constants outside Constants/: {len(constant_bad)}")
        for it in constant_bad:
            print(f"    {it['file']}:{it['line']} [{it['kind']}] {it['text']}")
    return 0 if not long_funcs and not comment_missing and not type_files and not constant_bad else 1


if __name__ == "__main__":
    sys.exit(main())
