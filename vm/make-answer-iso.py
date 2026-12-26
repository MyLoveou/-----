#!/usr/bin/env python3
"""Build the unattended-answer ISO for ThemePackLab (not part of product code)."""
from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "vendor"))
import pycdlib  # noqa: E402


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--index", type=int, required=True, help="WIM index for Windows 11 Pro")
    ap.add_argument("--root", default=r"D:\VMs\ThemePackLab")
    args = ap.parse_args()

    password = os.environ.get("THEME_LAB_PASSWORD")
    if not password:
        raise SystemExit("THEME_LAB_PASSWORD is not set")
    tpl = (HERE / "autounattend.template.xml").read_text(encoding="utf-8")
    xml = tpl.replace("__INDEX__", str(args.index)).replace("__PASSWORD__", password)
    if "__INDEX__" in xml or "__PASSWORD__" in xml:
        raise SystemExit("template placeholder not replaced")

    answer_dir = Path(args.root) / "ISO" / "answer"
    answer_dir.mkdir(parents=True, exist_ok=True)
    xml_path = answer_dir / "autounattend.xml"
    xml_path.write_text(xml, encoding="utf-8", newline="\n")
    iso_path = Path(args.root) / "ISO" / "ThemePackLab-answer.iso"

    iso = pycdlib.PyCdlib()
    iso.new(interchange_level=3, joliet=3, rock_ridge="1.09", vol_ident="THEMEPACK_ANSWER")
    iso.add_file(
        str(xml_path),
        iso_path="/AUTOUNATTEND.XML",
        rr_name="autounattend.xml",
        joliet_path="/autounattend.xml",
    )
    iso.write(str(iso_path))
    iso.close()
    print(f"wrote {iso_path} ({iso_path.stat().st_size} bytes) from index {args.index}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
