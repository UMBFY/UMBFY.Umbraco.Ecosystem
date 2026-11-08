#!/usr/bin/env python3
"""Rewrite UMBFY.Umbraco.Shared dependency versions inside packed .nupkg files."""

from __future__ import annotations

import shutil
import sys
import zipfile
from pathlib import Path
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET


def rewrite_nuspec_bytes(data: bytes, version_range: str) -> bytes | None:
    root = ET.fromstring(data)
    ns = ""
    if root.tag.startswith("{"):
        ns = root.tag.split("}", 1)[0][1:]

    def q(name: str) -> str:
        return f"{{{ns}}}{name}" if ns else name

    changed = False
    for dependency in root.iter(q("dependency")):
        if dependency.get("id") == "UMBFY.Umbraco.Shared":
            if dependency.get("version") != version_range:
                dependency.set("version", version_range)
                changed = True

    if not changed:
        return None

    if ns:
        ET.register_namespace("", ns)
    return ET.tostring(root, encoding="utf-8", xml_declaration=True)


def rewrite_nupkg(path: Path, version_range: str) -> bool:
    with zipfile.ZipFile(path, "r") as zin:
        names = zin.namelist()
        nuspec_names = [n for n in names if n.endswith(".nuspec")]
        if not nuspec_names:
            return False

        replacements: dict[str, bytes] = {}
        for name in nuspec_names:
            rewritten = rewrite_nuspec_bytes(zin.read(name), version_range)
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
    if len(sys.argv) < 3:
        print("usage: rewrite-nupkg-shared-range.py <version-range> <nupkg> [nupkg...]", file=sys.stderr)
        return 2

    version_range = sys.argv[1]
    any_changed = False
    for raw in sys.argv[2:]:
        path = Path(raw)
        if not path.is_file():
            continue
        if rewrite_nupkg(path, version_range):
            print(f"Rewrote UMBFY.Umbraco.Shared dependency to {version_range} in {path}")
            any_changed = True

    if not any_changed:
        print("No UMBFY.Umbraco.Shared dependency version changes required.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
