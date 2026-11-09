#!/usr/bin/env python3
"""Rewrite UMBFY dependency versions (Shared, and Hub with --dep) inside packed .nupkg files to public ranges."""

from __future__ import annotations

import shutil
import sys
import zipfile
from pathlib import Path
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET


def rewrite_nuspec_bytes(data: bytes, ranges: dict[str, str]) -> bytes | None:
    root = ET.fromstring(data)
    ns = ""
    if root.tag.startswith("{"):
        ns = root.tag.split("}", 1)[0][1:]

    def q(name: str) -> str:
        return f"{{{ns}}}{name}" if ns else name

    changed = False
    for dependency in root.iter(q("dependency")):
        version_range = ranges.get(dependency.get("id") or "")
        if version_range is not None and dependency.get("version") != version_range:
            dependency.set("version", version_range)
            changed = True

    if not changed:
        return None

    if ns:
        ET.register_namespace("", ns)
    return ET.tostring(root, encoding="utf-8", xml_declaration=True)


def rewrite_nupkg(path: Path, ranges: dict[str, str]) -> bool:
    with zipfile.ZipFile(path, "r") as zin:
        names = zin.namelist()
        nuspec_names = [n for n in names if n.endswith(".nuspec")]
        if not nuspec_names:
            return False

        replacements: dict[str, bytes] = {}
        for name in nuspec_names:
            rewritten = rewrite_nuspec_bytes(zin.read(name), ranges)
            if rewritten is not None:
                replacements[name] = rewritten

        if not replacements:
            return False

        # Prefer a temp dir on the same filesystem as the target nupkg so the
        # final swap does not fail with Errno 18 (Invalid cross-device link) when
        # /tmp and the workspace live on different mounts (GitHub Actions).
        with TemporaryDirectory(dir=str(path.parent)) as tmp:
            tmp_path = Path(tmp) / path.name
            with zipfile.ZipFile(tmp_path, "w", compression=zipfile.ZIP_DEFLATED) as zout:
                for item in zin.infolist():
                    payload = replacements.get(item.filename, zin.read(item.filename))
                    zout.writestr(item, payload)
            # shutil.move copies+unlinks across devices if rename is impossible.
            shutil.move(str(tmp_path), str(path))

    return True


def main() -> int:
    args = sys.argv[1:]
    ranges: dict[str, str] = {}
    while len(args) >= 2 and args[0] == "--dep":
        package_id, _, version_range = args[1].partition("=")
        if not package_id or not version_range:
            print(f"--dep expects ID=RANGE, got {args[1]!r}", file=sys.stderr)
            return 2
        ranges[package_id] = version_range
        args = args[2:]

    if len(args) < 2:
        print("usage: rewrite-nupkg-shared-range.py [--dep ID=RANGE ...] <shared-range> <nupkg> [nupkg...]", file=sys.stderr)
        return 2

    ranges["UMBFY.Umbraco.Shared"] = args[0]
    any_changed = False
    for raw in args[1:]:
        path = Path(raw)
        if not path.is_file():
            continue
        if rewrite_nupkg(path, ranges):
            print(f"Rewrote UMBFY dependency ranges ({', '.join(f'{k} {v}' for k, v in ranges.items())}) in {path}")
            any_changed = True

    if not any_changed:
        print("No UMBFY dependency version changes required.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
