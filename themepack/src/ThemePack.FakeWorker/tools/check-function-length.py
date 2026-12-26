#!/usr/bin/env python3
"""Conservatively measure C# function / property spans for the FakeWorker project.

A span runs from the first token of the member signature to the closing brace of its
block (or the terminating semicolon for expression-bodied members), counting every
line in between, including inline comments and blank lines. XML doc comments above a
member are not part of the span. Constructors, property getters/accessors and
expression-bodied properties are included; fields and consts are not.

Usage:
    python tools/check-function-length.py [--limit 50] [--all] <path> [<path> ...]

Exit code 0 when every measured member is <= limit, 1 otherwise.
"""

from __future__ import annotations

import argparse
import pathlib
import re
import sys


def mask_source(text: str) -> str:
    """Blank comments/strings/chars while preserving newlines so braces can be counted."""
    out = list(text)
    n = len(text)

    def blank(start: int, end: int) -> None:
        for k in range(start, end):
            if out[k] not in "\r\n":
                out[k] = " "

    i = 0
    while i < n:
        c = text[i]
        if c == "/" and i + 1 < n and text[i + 1] == "/":
            j = text.find("\n", i)
            j = n if j < 0 else j
            blank(i, j)
            i = j
        elif c == "/" and i + 1 < n and text[i + 1] == "*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            blank(i, j)
            i = j
        elif c == '"' or (c in "@$" and i + 1 < n and text[i + 1] in '@$"'):
            start = i
            j = i
            verbatim = False
            if text[j] in "@$":
                if text[j] == "@":
                    verbatim = True
                    j += 1
                if j < n and text[j] == "$":
                    j += 1
                if j < n and text[j] == "@":
                    verbatim = True
                    j += 1
            # text[j] is the opening quote (single or triple)
            triple = text[j : j + 3] == '"""'
            if triple:
                j += 3
                end = text.find('"""', j)
                j = n if end < 0 else end + 3
            else:
                j += 1
                while j < n:
                    if verbatim:
                        if text[j] == '"':
                            if j + 1 < n and text[j + 1] == '"':
                                j += 2
                                continue
                            j += 1
                            break
                        j += 1
                    else:
                        if text[j] == "\\":
                            j += 2
                            continue
                        if text[j] == '"':
                            j += 1
                            break
                        j += 1
            blank(start, j)
            i = j
        elif c == "'":
            j = i + 1
            while j < n:
                if text[j] == "\\":
                    j += 2
                    continue
                if text[j] == "'":
                    j += 1
                    break
                j += 1
            blank(i, j)
            i = j
        else:
            i += 1
    return "".join(out)


def next_nonspace(masked: str, i: int) -> int:
    n = len(masked)
    while i < n and masked[i].isspace():
        i += 1
    return i


def scan_to_semicolon(masked: str, i: int) -> int:
    """Return the index of the next ';' at paren/bracket/brace depth zero."""
    n = len(masked)
    pd = bd = brd = 0
    while i < n:
        ch = masked[i]
        if ch == "(":
            pd += 1
        elif ch == ")":
            pd -= 1
        elif ch == "[":
            bd += 1
        elif ch == "]":
            bd -= 1
        elif ch == "{":
            brd += 1
        elif ch == "}":
            brd -= 1
        elif ch == ";" and pd == 0 and bd == 0 and brd == 0:
            return i
        i += 1
    return n - 1


def is_function_header(header: str) -> bool:
    """Classify a member header: True for methods/ctors/properties, False for fields/consts."""
    if re.search(r"\b(const|class|record|struct|enum|interface|delegate)\b", header):
        return False
    pd = bd = 0
    i = 0
    while i < len(header):
        ch = header[i]
        if ch == "(":
            pd += 1
        elif ch == ")":
            pd -= 1
        elif ch == "[":
            bd += 1
        elif ch == "]":
            bd -= 1
        elif pd == 0 and bd == 0:
            if header.startswith("=>", i):
                return True
            if ch == "{":
                return True
            if ch == "=" and not header.startswith("==", i) and (i == 0 or header[i - 1] not in "!<>="):
                return False
        i += 1
    return "(" in header


def scan_member(masked: str, start: int) -> tuple[int, int]:
    """Return (header_end, member_end) indexes for the member starting at start."""
    n = len(masked)
    pd = bd = 0
    j = start
    while j < n:
        ch = masked[j]
        if ch == "(":
            pd += 1
        elif ch == ")":
            pd -= 1
        elif ch == "[":
            bd += 1
        elif ch == "]":
            bd -= 1
        elif pd == 0 and bd == 0:
            if masked.startswith("=>", j):
                return j, scan_to_semicolon(masked, j)
            if ch == "{":
                break
            if ch == ";":
                return j, j
        j += 1
    if j >= n:
        return n - 1, n - 1
    if masked[j] == ";":
        return j, j

    # Block-bodied member: match the opening brace, then consume a trailing ';' or initializer.
    k = j
    depth = 0
    while k < n:
        if masked[k] == "{":
            depth += 1
        elif masked[k] == "}":
            depth -= 1
            if depth == 0:
                break
        k += 1
    m = next_nonspace(masked, k + 1)
    if m < n and masked[m] == ";":
        return j, m
    if m < n and masked[m] == "=" and not masked.startswith("=>", m):
        return j, scan_to_semicolon(masked, m)
    return j, k


def collect_functions(masked: str) -> list[tuple[int, int]]:
    """Return (start_index, end_index) spans for every function-like member in one file."""
    spans: list[tuple[int, int]] = []
    n = len(masked)
    i = 0
    depth = 0
    boundary = False
    while i < n:
        c = masked[i]
        if c.isspace():
            i += 1
            continue
        if depth == 1 and boundary and c != "}":
            header_end, end = scan_member(masked, i)
            terminator = " {"
            if masked.startswith("=>", header_end):
                terminator = " =>"
            elif masked[header_end] == ";":
                terminator = ";"
            if is_function_header(masked[i:header_end] + terminator):
                spans.append((i, end))
            i = end + 1
            boundary = True
            continue
        if c == "{":
            depth += 1
            i += 1
            boundary = depth == 1
            continue
        if c == "}":
            depth -= 1
            i += 1
            boundary = depth == 1
            continue
        i += 1
        boundary = False
    return spans


def measure_file(path: pathlib.Path) -> list[tuple[int, int, str]]:
    """Return (start_line, line_count, signature_preview) for each function in path."""
    text = path.read_text(encoding="utf-8")
    masked = mask_source(text)
    result = []
    for start, end in collect_functions(masked):
        start_line = masked.count("\n", 0, start) + 1
        end_line = masked.count("\n", 0, end) + 1
        sig = re.sub(r"\s+", " ", text[start : min(len(text), start + 100)]).strip()
        result.append((start_line, end_line - start_line + 1, sig))
    return result


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("paths", nargs="+", help="C# files or directories to scan")
    parser.add_argument("--limit", type=int, default=50, help="maximum allowed span in lines (default: 50)")
    parser.add_argument("--all", action="store_true", help="print every member, not just the top offenders")
    args = parser.parse_args()

    files: list[pathlib.Path] = []
    for raw in args.paths:
        p = pathlib.Path(raw)
        if p.is_dir():
            files.extend(sorted(p.rglob("*.cs")))
        elif p.suffix == ".cs":
            files.append(p)
    files = [f for f in files if not any(part in {"bin", "obj"} for part in f.parts)]

    measured: list[tuple[int, str, int, str]] = []
    for path in files:
        for start_line, length, sig in measure_file(path):
            measured.append((length, str(path), start_line, sig))
    measured.sort(key=lambda row: (-row[0], row[1], row[2]))

    print(f"files scanned: {len(files)}; functions/ctors/properties: {len(measured)}; limit: {args.limit}")
    print("\nTop members by span (signature line -> closing brace / semicolon, inclusive):")
    shown = measured if args.all else measured[:20]
    for length, path, line, sig in shown:
        marker = "FAIL" if length > args.limit else "ok  "
        print(f"  {marker} {length:>3} lines  {path}:{line}  {sig[:88]}")

    over = [row for row in measured if row[0] > args.limit]
    if measured:
        print(f"\nmax span: {measured[0][0]} lines -> {measured[0][1]}:{measured[0][2]}")
    if over:
        print(f"VIOLATIONS: {len(over)} member(s) exceed {args.limit} lines")
        return 1
    print(f"OK: all measured members are <= {args.limit} lines")
    return 0


if __name__ == "__main__":
    sys.exit(main())
