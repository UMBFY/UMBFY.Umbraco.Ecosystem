"""Generates the UMBFY package icons: one brand frame, one glyph per package.

Every icon is the same tile (brand navy), the same teal hexagon ring taken from the UMBFY mark, and a white glyph
inside the ring that says what the package does. The Hub keeps the mark's own "U".

    python3 tools/package-icons/generate.py          # writes tools/package-icons/svg/*.svg
    node tools/package-icons/render.mjs              # renders 512px PNGs into each package's icon.png

The ring and the "U" are the paths of src/Ecosystem/UMBFY.Ecosystem.Ui/wwwroot/brand/favicon.svg (mark units:
182 x 205). Glyphs are drawn in a 100 x 100 box that is placed inside the ring.
"""

from pathlib import Path

HERE = Path(__file__).resolve().parent
MARK = Path(HERE.parents[1], "src/Ecosystem/UMBFY.Ecosystem.Ui/wwwroot/brand/favicon.svg")

NAVY = "#071B30"
NAVY_LIGHT = "#0E3150"
TEAL = "#008F98"
TEAL_LIGHT = "#3CC7CE"
WHITE = "#FFFFFF"

SIZE = 512
RADIUS = 112

# Line glyph defaults: white strokes with round ends.
LINE = f'fill="none" stroke="{WHITE}" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"'


def mark_paths() -> tuple[str, str]:
    import re

    paths = re.findall(r'd="([^"]+)"', MARK.read_text(encoding="utf-8"))
    return paths[0], paths[1]


GLYPHS: dict[str, str] = {
    # A web page assembled from blocks: frame, bar, hero, three cards.
    "StarterKit": f"""
      <rect x="8" y="12" width="84" height="76" rx="9" {LINE}/>
      <path d="M8 30 H92" {LINE}/>
      <circle cx="19" cy="21" r="2.6" fill="{WHITE}"/><circle cx="27" cy="21" r="2.6" fill="{WHITE}"/>
      <rect x="18" y="39" width="64" height="18" rx="3.5" fill="{TEAL_LIGHT}"/>
      <rect x="18" y="64" width="18" height="14" rx="3" fill="{WHITE}"/>
      <rect x="41" y="64" width="18" height="14" rx="3" fill="{WHITE}"/>
      <rect x="64" y="64" width="18" height="14" rx="3" fill="{WHITE}"/>""",
    # A shield with a check: references protected before delete and publish.
    "ContentGuard": f"""
      <path d="M50 8 L84 20 V46 C84 68 69 83 50 92 C31 83 16 68 16 46 V20 Z" {LINE}/>
      <path d="M34 50 L46 62 L67 39" fill="none" stroke="{TEAL_LIGHT}" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"/>""",
    # Two editors side by side: presence and editing awareness.
    "Collaboration": f"""
      <circle cx="35" cy="34" r="12" {LINE}/>
      <path d="M12 82 C12 64 22 56 35 56 C48 56 58 64 58 82" {LINE}/>
      <circle cx="68" cy="38" r="10" fill="none" stroke="{TEAL_LIGHT}" stroke-width="8"/>
      <path d="M62 58 C64 57 66 57 68 57 C80 57 88 65 88 82" fill="none" stroke="{TEAL_LIGHT}" stroke-width="8" stroke-linecap="round"/>""",
    # Two opposite arrows: content moving between sites.
    "SiteTransfer": f"""
      <path d="M14 34 H80 M66 20 L80 34 L66 48" {LINE}/>
      <path d="M86 68 H20 M34 54 L20 68 L34 82" fill="none" stroke="{TEAL_LIGHT}" stroke-width="8" stroke-linecap="round" stroke-linejoin="round"/>""",
    # Stacked images with a sort arrow: ordering the media library.
    "MediaOrder": f"""
      <rect x="8" y="8" width="58" height="18" rx="4" {LINE}/>
      <rect x="8" y="41" width="58" height="18" rx="4" {LINE}/>
      <rect x="8" y="74" width="58" height="18" rx="4" {LINE}/>
      <path d="M84 12 V88 M74 78 L84 90 L94 78" fill="none" stroke="{TEAL_LIGHT}" stroke-width="8" stroke-linecap="round" stroke-linejoin="round"/>""",
    # Two toggles, one on and one off: rules that show and require fields.
    "PropertyRules": f"""
      <rect x="10" y="18" width="80" height="26" rx="13" {LINE}/>
      <circle cx="77" cy="31" r="8" fill="{TEAL_LIGHT}"/>
      <rect x="10" y="56" width="80" height="26" rx="13" {LINE}/>
      <circle cx="23" cy="69" r="8" fill="{WHITE}"/>""",
    # A pen with a spark: writing and improving content.
    "ContentStudio": f"""
      <path d="M18 82 L22 64 L62 24 L76 38 L36 78 Z M54 32 L68 46" {LINE}/>
      <path d="M80 60 L83 69 L92 72 L83 75 L80 84 L77 75 L68 72 L77 69 Z" fill="{TEAL_LIGHT}"/>
      <path d="M82 14 L84 19 L89 21 L84 23 L82 28 L80 23 L75 21 L80 19 Z" fill="{WHITE}"/>""",
}

# The glyph box sits in the ring's inner space (mark units).
GLYPH_TRANSFORM = "translate(36.5 47.5) scale(1.1)"


def tile(inner: str, title: str) -> str:
    ring, _ = mark_paths()
    # The mark is 182 x 205; scale it to about 78 % of the tile's height and centre it.
    scale = 400 / 205
    tx = (SIZE - 182 * scale) / 2
    ty = (SIZE - 205 * scale) / 2
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {SIZE} {SIZE}" width="{SIZE}" height="{SIZE}" role="img" aria-label="{title}">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="{NAVY_LIGHT}"/>
      <stop offset="1" stop-color="{NAVY}"/>
    </linearGradient>
  </defs>
  <rect width="{SIZE}" height="{SIZE}" rx="{RADIUS}" fill="url(#bg)"/>
  <g transform="translate({tx:.2f} {ty:.2f}) scale({scale:.5f})">
    <path fill="{TEAL}" fill-rule="evenodd" d="{ring}"/>
    {inner}
  </g>
</svg>
"""


def main() -> None:
    out = HERE / "svg"
    out.mkdir(exist_ok=True)
    _, u = mark_paths()
    (out / "Hub.svg").write_text(tile(f'<path fill="{WHITE}" fill-rule="evenodd" d="{u}"/>', "UMBFY Hub"), encoding="utf-8")
    for name, glyph in GLYPHS.items():
        inner = f'<g transform="{GLYPH_TRANSFORM}">{glyph}\n    </g>'
        (out / f"{name}.svg").write_text(tile(inner, f"UMBFY {name}"), encoding="utf-8")
    print("wrote", len(GLYPHS) + 1, "icons to", out)


if __name__ == "__main__":
    main()
