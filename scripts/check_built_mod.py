#!/usr/bin/env python3
"""Check that a built mod folder ships DLLs that match its Defs.

Run this on the folder you are about to upload (or zip) after building:

    python3 scripts/check_built_mod.py "Deep Colony"
    python3 scripts/check_built_mod.py "E:/SteamLibrary/steamapps/workshop/content/294100/3773568314"

It fails when a MainButtonDef names a tabWindowClass that is not in every
shipped DLL. That is what happens when Defs are new but the DLLs are left over
from an older build: the game cannot open the tab and says the main tab window
is missing. It also warns when the 1.6 and 1.7 DLLs are byte-identical, which
usually means one of them was never rebuilt.

Stdlib only.
"""
from __future__ import annotations

import hashlib
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

VERSION_FOLDERS = ("1.6", "1.7")


def tab_classes(mod: Path) -> set[str]:
    found: set[str] = set()
    defs = mod / "Defs"
    if not defs.is_dir():
        return found
    for xml in defs.rglob("*.xml"):
        try:
            root = ET.parse(xml).getroot()
        except ET.ParseError:
            continue
        for node in root.iter("tabWindowClass"):
            name = (node.text or "").strip()
            if name:
                found.add(name)
    return found


def shipped_dlls(mod: Path) -> dict[str, list[Path]]:
    out: dict[str, list[Path]] = {}
    for ver in VERSION_FOLDERS:
        folder = mod / ver / "Assemblies"
        if folder.is_dir():
            dlls = sorted(folder.glob("*.dll"))
            if dlls:
                out[ver] = dlls
    return out


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    mod = Path(sys.argv[1])
    if not (mod / "About" / "About.xml").is_file():
        print(f"not a mod folder (no About/About.xml): {mod}")
        return 2

    classes = tab_classes(mod)
    dlls = shipped_dlls(mod)
    errors: list[str] = []
    warnings: list[str] = []

    if classes and not dlls:
        errors.append("Defs name a tabWindowClass but no 1.6/1.7 Assemblies DLL was found")

    for ver, paths in dlls.items():
        blob = b"".join(p.read_bytes() for p in paths)
        for full in sorted(classes):
            # Type names sit in the metadata string heap as plain UTF-8 without
            # the namespace, so search for the short name with a NUL after it.
            short = full.rsplit(".", 1)[-1].encode("utf-8") + b"\x00"
            if short not in blob:
                errors.append(f"{ver}: tabWindowClass {full} is not in {', '.join(p.name for p in paths)}")

    if len(dlls) == len(VERSION_FOLDERS):
        digests = {
            ver: hashlib.sha256(b"".join(p.read_bytes() for p in paths)).hexdigest()
            for ver, paths in dlls.items()
        }
        if len(set(digests.values())) == 1:
            warnings.append("1.6 and 1.7 DLLs are identical; was each one built from its own csproj?")

    for line in warnings:
        print(f"WARNING: {line}")
    if errors:
        print(f"FAILED ({len(errors)}): the DLLs do not match the Defs; rebuild before uploading.")
        for line in errors:
            print(f"  {line}")
        return 1
    print(f"OK: {mod.name} ({len(classes)} tab class(es), DLLs for {', '.join(dlls) or 'none'})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
