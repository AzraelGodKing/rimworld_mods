#!/usr/bin/env python3
"""Check that a built mod folder ships DLLs that match its Defs.

Run this on the folder you are about to upload (or zip) after building:

    python3 scripts/check_built_mod.py "Deep Colony"
    python3 scripts/check_built_mod.py "E:/SteamLibrary/steamapps/workshop/content/294100/3773568314"

It fails when Defs or Patches name a type in the mod's own namespaces (a
Class="..." attribute, a <tabWindowClass>, <workerClass> or other class field,
a <li> in placeWorkers, or a <Namespace.TypeDef> element) that is not in every
shipped DLL. That is what happens when Defs are new but the DLLs are left over
from an older build: the game logs "Could not find type named ..." and the
feature silently stops working. It also warns when the 1.6 and 1.7 DLLs are byte-identical, which
usually means one of them was never rebuilt.

Stdlib only.
"""
from __future__ import annotations

import hashlib
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

VERSION_FOLDERS = ("1.6", "1.7")


NAMESPACE_RE = re.compile(r"^\s*namespace\s+([A-Za-z_][\w.]*)", re.M)


def mod_namespaces(mod: Path) -> set[str]:
    found: set[str] = set()
    source = mod / "Source"
    if not source.is_dir():
        return found
    for cs in source.rglob("*.cs"):
        if any(part in ("obj", "bin") for part in cs.parts):
            continue
        for match in NAMESPACE_RE.finditer(cs.read_text(encoding="utf-8", errors="ignore")):
            found.add(match.group(1))
    return found


def referenced_types(mod: Path, namespaces: set[str]) -> set[str]:
    """Every Namespace.Type the mod's XML names, for the mod's own namespaces."""
    if not namespaces:
        return set()
    ns = "|".join(re.escape(n) for n in sorted(namespaces, key=len, reverse=True))
    pattern = re.compile(rf"(?<![\w.])(?:{ns})\.[A-Za-z_]\w*(?![\w.])")
    found: set[str] = set()
    for folder in ("Defs", "Patches"):
        root = mod / folder
        if not root.is_dir():
            continue
        for xml in root.rglob("*.xml"):
            text = xml.read_text(encoding="utf-8", errors="ignore")
            text = re.sub(r"<!--.*?-->", "", text, flags=re.S)
            found.update(pattern.findall(text))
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

    dlls = shipped_dlls(mod)
    namespaces = mod_namespaces(mod)
    if not namespaces:
        # Uploaded folders have no Source; the DLL name is the root namespace.
        namespaces = {p.stem for paths in dlls.values() for p in paths}
    classes = referenced_types(mod, namespaces)
    errors: list[str] = []
    warnings: list[str] = []

    if classes and not dlls:
        errors.append("Defs name the mod's own types but no 1.6/1.7 Assemblies DLL was found")

    for ver, paths in dlls.items():
        blob = b"".join(p.read_bytes() for p in paths)
        for full in sorted(classes):
            # Type names sit in the metadata string heap as plain UTF-8 without
            # the namespace, so search for the short name with a NUL after it.
            short = full.rsplit(".", 1)[-1].encode("utf-8") + b"\x00"
            if short not in blob:
                errors.append(f"{ver}: {full} is not in {', '.join(p.name for p in paths)}")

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
    print(f"OK: {mod.name} ({len(classes)} referenced type(s), DLLs for {', '.join(dlls) or 'none'})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
