"""Draws the Starter Kit's Block Grid thumbnails (the pictures in Umbraco's "Add block" picker).

Run from the repository root: python3 tools/block-thumbnails/generate.py
Writes one SVG per block to src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/block-thumbnails/.

Style (owner-approved, #265 follow-up): UMBFY navy ground, UMBFY blue #3879ff, sky blue and white; a honeycomb
watermark fading from the top-right; one large half hexagon cut by an edge, on a different side per block; the UMBFY
hexagon mark bottom-right. The drawing shows how the block is laid out, never real content or a theme.
A new block needs a drawing here and an entry in BlockGridLayout (BlockThumbnailTests fails without one).
"""
import html
import math
import os

OUT = "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/block-thumbnails"
NAVY, PANEL, BLUE, SKY, W, DIM, PALE = "#0f1b3d", "#18264f", "#3879ff", "#8fb3ff", "#ffffff", "#4a5a85", "#cfe0ff"


def hexpath(cx, cy, r):
    pts = [(cx + r * math.cos(math.radians(60 * i - 90)), cy + r * math.sin(math.radians(60 * i - 90))) for i in range(6)]
    return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in pts) + " Z"


# Where the large half hexagon sits; blocks take these in turn so neighbours differ.
SPOTS = [(10, 295, 125), (395, 5, 120), (150, 315, 115), (20, -10, 115), (410, 250, 120), (-10, 70, 120)]


def frame(name, body, spot):
    cx, cy, r = spot
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 300" role="img" aria-label="{html.escape(name)}">
<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#14245a"/><stop offset="1" stop-color="{NAVY}"/></linearGradient>
<pattern id="hx" width="27.71" height="48" patternUnits="userSpaceOnUse"><path d="M13.86 0l13.85 8v16l-13.85 8L0 24V8zM13.86 32v16" fill="none" stroke="{SKY}" stroke-width="1.2"/></pattern>
<linearGradient id="hf" x1="1" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".9"/><stop offset=".55" stop-color="#fff" stop-opacity=".25"/><stop offset=".8" stop-color="#fff" stop-opacity="0"/></linearGradient>
<mask id="hm"><rect width="400" height="300" fill="url(#hf)"/></mask><clipPath id="cl"><rect width="400" height="300" rx="14"/></clipPath></defs>
<rect width="400" height="300" rx="14" fill="url(#g)"/>
<rect width="400" height="300" rx="14" fill="url(#hx)" mask="url(#hm)" opacity=".28"/>
<g clip-path="url(#cl)"><path d="{hexpath(cx, cy, r)}" fill="{BLUE}" opacity=".3"/><path d="{hexpath(cx, cy, r)}" fill="none" stroke="{SKY}" stroke-width="2.5" opacity=".6"/><path d="{hexpath(cx, cy, r * .64)}" fill="none" stroke="{SKY}" stroke-width="2" opacity=".35"/></g>
<path d="M378 268l10 5.8v11.6l-10 5.8-10-5.8v-11.6z" fill="none" stroke="{BLUE}" stroke-width="2.5"/>
{body}
</svg>
'''


def r(x, y, w, h, fill, rx=4, extra=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{fill}"{extra}/>'


def bars(x, y, ws, h=7, gap=13, fill=DIM):
    return "".join(r(x, y + i * gap, w, h, fill, 3.5) for i, w in enumerate(ws))


def head(x, y, w, h=14):
    return r(x, y, w, h, W, 6)


def btn(x, y, w, ghost=False, h=22):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="7" fill="{"none" if ghost else BLUE}" stroke="{W if ghost else BLUE}" stroke-width="2"/>'


def panel(x, y, w, h, fill=PANEL, rx=10):
    return r(x, y, w, h, fill, rx)


def outline(x, y, w, h, stroke=SKY, rx=10, dash=""):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="none" stroke="{stroke}" stroke-width="2"{d}/>'


def pic(x, y, w, h, rx=8, fill=BLUE):
    return (r(x, y, w, h, fill, rx)
            + f'<circle cx="{x + w * .3:.1f}" cy="{y + h * .32:.1f}" r="{min(w, h) * .09:.1f}" fill="{W}" opacity=".85"/>'
            + f'<path d="M{x + w * .08:.1f} {y + h * .88:.1f} L{x + w * .38:.1f} {y + h * .5:.1f} L{x + w * .58:.1f} {y + h * .72:.1f} '
              f'L{x + w * .72:.1f} {y + h * .6:.1f} L{x + w * .92:.1f} {y + h * .88:.1f} Z" fill="{W}" opacity=".85"/>')


def dot(cx, cy, rad, fill=BLUE):
    return f'<circle cx="{cx}" cy="{cy}" r="{rad}" fill="{fill}"/>'


def check(x, y, color=W):
    return f'<path d="M{x} {y}l3.5 3.5 7-7" stroke="{color}" stroke-width="2.5" fill="none" stroke-linecap="round" stroke-linejoin="round"/>'


def line(d, color=SKY, w=2.5, extra=""):
    return f'<path d="{d}" stroke="{color}" stroke-width="{w}" fill="none" stroke-linecap="round" stroke-linejoin="round"{extra}/>'


def title(y=34):
    return head(120, y, 160) + bars(150, y + 22, [100], 6, fill=SKY)


B = {}

# Layout
B["section"] = ("Section", outline(30, 30, 340, 236, SKY, 14, "8 6") + head(56, 56, 150) + bars(56, 80, [220, 180], 6)
                + panel(56, 116, 140, 120) + panel(206, 116, 140, 120) + bars(72, 134, [90, 70, 100], 6, 14) + pic(220, 130, 112, 92, 8)
                + dot(200, 30, 12) + line("M194 30h12M200 24v12", W, 2.5))
B["two-columns"] = ("Two Columns", "".join(outline(30 + i * 174, 36, 166, 228, SKY, 12, "8 6") for i in range(2))
                    + head(48, 58, 120) + bars(48, 84, [128, 110, 124, 96, 116], 6, 14) + btn(48, 168, 64)
                    + pic(222, 56, 130, 110, 10) + bars(222, 182, [120, 96], 6, 14))
B["three-columns"] = ("Three Columns", "".join(outline(26 + i * 118, 40, 110, 220, SKY, 12, "8 6") + dot(81 + i * 118, 76, 16, BLUE if i != 1 else SKY)
                                               + r(51 + i * 118, 108, 60, 10, W, 4) + bars(44 + i * 118, 130, [74, 66, 70, 52], 6, 13) for i in range(3)))
B["spacer"] = ("Spacer", panel(40, 34, 320, 74) + bars(60, 54, [200, 160], 7, 15) + panel(40, 192, 320, 74) + bars(60, 212, [220, 140], 7, 15)
               + line("M200 120v60", W, 2.5) + line("M190 128l10-10 10 10M190 172l10 10 10-10", W, 2.5)
               + line("M60 150h110M230 150h110", SKY, 2, ' stroke-dasharray="6 6"'))

# Heroes
B["hero"] = ("Hero", bars(32, 48, [56], 6, fill=SKY) + head(32, 64, 170, 18) + head(32, 88, 130, 18)
             + bars(32, 120, [170, 150, 104]) + btn(32, 170, 70) + btn(110, 170, 70, True) + pic(222, 36, 150, 170, 14))

# Content
B["text"] = ("Text", head(48, 44, 200, 18) + bars(48, 80, [304, 290, 300, 240], 7, 15) + bars(48, 152, [300, 280, 304, 200], 7, 15) + r(48, 222, 60, 7, BLUE, 3.5))
B["code"] = ("Code Block", panel(36, 34, 328, 226, "#0a1330", 12) + "".join(dot(56 + i * 16, 52, 5, c) for i, c in enumerate([BLUE, SKY, DIM]))
             + "".join(r(56 + ind, 76 + i * 20, w, 8, c, 4) for i, (ind, w, c) in enumerate(
                 [(0, 70, BLUE), (0, 140, SKY), (24, 110, W), (24, 160, PALE), (48, 90, BLUE), (24, 120, SKY), (0, 40, BLUE), (0, 150, DIM), (24, 100, W)]))
             + r(300, 52, 44, 14, PANEL, 5))
B["text-image"] = ("Text + Image", bars(36, 60, [50], 6, fill=SKY) + head(36, 76, 150, 16) + bars(36, 106, [160, 150, 160, 120], 7, 14) + btn(36, 176, 70)
                   + pic(212, 44, 156, 196, 14))
B["image"] = ("Image", pic(36, 30, 328, 196, 14) + bars(36, 240, [180], 7, fill=SKY))
B["faq"] = ("FAQ", "".join(
    r(32, y, 336, h, BLUE if i == 0 else PANEL, 9) + r(48, y + 11, [180, 160, 200, 140][i], 9, W, 4)
    + (line(f"M340 {y + 16}h12", W, 3) if i == 0 else line(f"M340 {y + 15}h12M346 {y + 9}v12", BLUE, 3))
    + (bars(48, y + 32, [260, 220], 6, 13, fill=PALE) if i == 0 else "")
    for i, (y, h) in enumerate([(34, 70), (116, 30), (154, 30), (192, 30)])))
B["tabs"] = ("Tabs", r(36, 40, 96, 30, BLUE, 8) + r(140, 40, 96, 30, PANEL, 8) + r(244, 40, 96, 30, PANEL, 8)
             + r(56, 52, 56, 7, W, 3.5) + r(160, 52, 56, 7, DIM, 3.5) + r(264, 52, 56, 7, DIM, 3.5)
             + panel(36, 80, 328, 170, PANEL, 12) + head(56, 100, 140) + bars(56, 126, [240, 220, 250, 180], 7, 15) + pic(256, 176, 92, 60, 8))
B["schedule"] = ("Schedule", "".join(panel(36, 36 + i * 56, 328, 46) + r(50, 48 + i * 56, 56, 22, BLUE if i == 0 else SKY, 6)
                                     + r(120, 48 + i * 56, [150, 120, 170, 140][i], 9, W, 4) + bars(120, 64 + i * 56, [190], 6, fill=DIM) for i in range(4)))
B["search-results"] = ("Search Results", r(36, 34, 328, 40, W, 10) + f'<circle cx="62" cy="54" r="9" fill="none" stroke="{BLUE}" stroke-width="3"/>'
                       + line("M69 61l8 8", BLUE, 3) + r(86, 50, 120, 8, PALE, 4) + btn(290, 43, 62)
                       + "".join(r(36, 92 + i * 56, 6, 40, BLUE if i == 0 else SKY, 3) + r(54, 94 + i * 56, [190, 160, 210][i], 10, W, 5)
                                 + bars(54, 112 + i * 56, [280, 220], 6, 12) for i in range(3)))

# Features & lists
B["features"] = ("Features", title(30) + "".join(
    dot(70 + (i % 3) * 110, 100 + (i // 3) * 86, 16, BLUE if i % 2 == 0 else SKY) + r(50 + (i % 3) * 110, 124 + (i // 3) * 86, 60, 9, W, 4)
    + bars(50 + (i % 3) * 110, 140 + (i // 3) * 86, [84, 64], 6, 11) for i in range(6)))
B["icon-list"] = ("Icon List", head(40, 36, 160) + "".join(
    dot(54, 86 + i * 44, 13) + check(48, 86 + i * 44) + r(78, 78 + i * 44, [170, 140, 190, 120][i], 9, W, 4) + bars(78, 94 + i * 44, [240], 6)
    for i in range(4)))
B["process"] = ("Process", title(30) + line("M76 130H324", SKY, 3, ' stroke-dasharray="2 8"') + "".join(
    dot(76 + i * 124, 130, 24, BLUE if i == 0 else PANEL) + f'<circle cx="{76 + i * 124}" cy="130" r="24" fill="none" stroke="{BLUE}" stroke-width="3"/>'
    + r(66 + i * 124, 124, 20, 12, W, 4) + r(36 + i * 124, 172, 80, 10, W, 5) + bars(36 + i * 124, 192, [80, 62, 72], 6, 12) for i in range(3)))
B["cards"] = ("Cards", f'<rect x="120" y="34" width="160" height="14" rx="6" fill="{W}"/>' + bars(150, 56, [100], 6, fill=SKY) + "".join(
    panel(30 + i * 116, 76, 104, 160) + pic(30 + i * 116, 76, 104, 62, 10, BLUE if i != 1 else SKY) + r(42 + i * 116, 150, 66, 10, W, 4)
    + bars(42 + i * 116, 170, [80, 70, 52], 6, 12) + r(42 + i * 116, 212, 40, 8, BLUE, 4) for i in range(3)))
B["case-studies"] = ("Case Studies", pic(34, 32, 160, 106, 12) + bars(212, 48, [50], 6, fill=SKY) + head(212, 62, 140) + bars(212, 88, [150, 130, 140], 6, 12) + r(212, 120, 60, 8, BLUE, 4)
                     + bars(34, 172, [50], 6, fill=SKY) + head(34, 186, 140) + bars(34, 212, [150, 130], 6, 12) + r(34, 240, 60, 8, BLUE, 4) + pic(206, 160, 160, 100, 12, SKY))
B["page-listing"] = ("Page Listing", "".join(panel(36, 34 + i * 58, 328, 48) + pic(46, 41 + i * 58, 56, 34, 6, BLUE if i % 2 == 0 else SKY)
                                             + r(116, 46 + i * 58, [160, 130, 180, 150][i], 9, W, 4) + bars(116, 62 + i * 58, [200], 6)
                                             + line(f"M336 {52 + i * 58}l7 7-7 7", SKY, 3) for i in range(4)))
B["site-map"] = ("Site Map", r(160, 32, 80, 30, BLUE, 8) + r(176, 43, 48, 8, W, 4) + line("M200 62v20M80 82h240M80 82v18M200 82v18M320 82v18", SKY, 2.5)
                 + "".join(r(40 + i * 120, 100, 80, 26, PANEL, 7) + r(52 + i * 120, 109, 56, 8, W, 4)
                           + line(f"M{56 + i * 120} 126v{90}M{56 + i * 120} 150h18M{56 + i * 120} 182h18M{56 + i * 120} 214h18", DIM, 2)
                           + bars(80 + i * 120, 146, [44, 52, 40], 7, 32, fill=SKY) for i in range(3)))

# Social proof
B["testimonials"] = ("Testimonials", panel(40, 34, 320, 200, PANEL, 14)
                     + f'<path d="M70 70c-14 0-20 10-20 22v20h22V92H60c0-8 4-12 12-12zM110 70c-14 0-20 10-20 22v20h22V92h-12c0-8 4-12 12-12z" fill="{BLUE}"/>'
                     + bars(130, 76, [200, 190, 170], 8, 16, fill=PALE) + bars(70, 128, [280, 210], 8, 16, fill=PALE)
                     + dot(84, 196, 18, SKY) + r(112, 186, 90, 9, W, 4) + bars(112, 202, [60], 6, fill=SKY)
                     + "".join(dot(186 + i * 14, 254, 4, BLUE if i == 0 else DIM) for i in range(3)))
B["statistics"] = ("Statistics", title(30) + "".join(
    panel(30 + i * 116, 84, 104, 150) + r(46 + i * 116, 108, 72, 30, W, 8) + r(46 + i * 116, 150, 60, 8, SKY, 4) + bars(46 + i * 116, 168, [72, 56], 6, 12)
    + line(f"M{46 + i * 116} 218l16-10 14 6 22-16", BLUE, 3) for i in range(3)))
B["logos"] = ("Logos", title(30) + "".join(
    panel(34 + (i % 4) * 84, 92 + (i // 4) * 78, 72, 60, PANEL, 10)
    + [dot(70 + (i % 4) * 84, 122 + (i // 4) * 78, 14, SKY), r(50 + (i % 4) * 84, 114 + (i // 4) * 78, 40, 16, BLUE, 8),
       f'<path d="{hexpath(70 + (i % 4) * 84, 122 + (i // 4) * 78, 15)}" fill="{PALE}"/>', r(48 + (i % 4) * 84, 116 + (i // 4) * 78, 44, 12, W, 3)][i % 4]
    for i in range(8)))
B["team"] = ("Team", title(30) + "".join(
    panel(30 + i * 116, 84, 104, 160) + dot(82 + i * 116, 128, 28, BLUE if i != 1 else SKY)
    + f'<circle cx="{82 + i * 116}" cy="120" r="10" fill="{W}" opacity=".85"/><path d="M{64 + i * 116} 148c4-12 32-12 36 0" fill="{W}" opacity=".85"/>'
    + r(52 + i * 116, 172, 60, 9, W, 4) + bars(56 + i * 116, 190, [52], 6, fill=SKY) + "".join(dot(68 + i * 116 + j * 14, 220, 4, DIM) for j in range(3)) for i in range(3)))

# Conversion
B["call-to-action"] = ("Call to Action", r(30, 54, 340, 170, BLUE, 16) + head(96, 88, 208, 16) + head(126, 112, 148, 16) + bars(130, 140, [140], 6, fill=PALE)
                       + r(114, 166, 80, 26, W, 8) + f'<rect x="206" y="166" width="80" height="26" rx="8" fill="none" stroke="{W}" stroke-width="2"/>')


def plan(x, y, h, hi):
    s = r(x, y, 100, h, BLUE if hi else PANEL, 10)
    s += r(x + 14, y + 16, 44, 7, W if hi else SKY, 3, ' opacity=".8"') + r(x + 14, y + 30, 58, 18, W, 5)
    s += "".join(check(x + 15, y + 68 + j * 15, W if hi else BLUE) + r(x + 30, y + 64 + j * 15, [52, 44, 56, 40][j], 6, PALE if hi else DIM, 3) for j in range(4))
    s += r(x + 14, y + h - 34, 72, 22, W, 7) if hi else btn(x + 14, y + h - 34, 72, True)
    return s


B["pricing"] = ("Pricing", plan(36, 56, 190, False) + plan(150, 34, 222, True) + plan(264, 56, 190, False))
B["countdown"] = ("Countdown", title(36) + "".join(panel(36 + i * 84, 96, 72, 84, BLUE if i == 0 else PANEL, 12) + r(50 + i * 84, 118, 44, 28, W, 6)
                                                    + r(56 + i * 84, 158, 32, 7, SKY, 3) for i in range(4)) + btn(150, 206, 100, False, 26))
B["contact-form"] = ("Contact Form", head(40, 34, 150) + "".join(r(40, 58 + i * 42, 50, 6, SKY, 3)
                                                                 + outline(40, 72 + i * 42 - 6, 150 if i < 2 else 320, 28, SKY, 8) for i in range(2))
                     + outline(210, 66, 150, 28, SKY, 8) + outline(210, 108, 150, 28, SKY, 8) + outline(40, 150, 320, 66, SKY, 8)
                     + bars(54, 162, [200, 160], 6, 13, fill=DIM) + btn(40, 230, 110, False, 26))
B["newsletter"] = ("Newsletter", f'<rect x="150" y="34" width="100" height="70" rx="10" fill="{BLUE}"/>' + line("M156 42l44 34 44-34", W, 3)
                   + head(110, 122, 180) + bars(130, 146, [140], 6, fill=SKY)
                   + r(60, 176, 200, 40, W, 10) + r(76, 192, 110, 8, PALE, 4) + r(268, 176, 72, 40, BLUE, 10) + r(282, 192, 44, 8, W, 4))

# Media
B["gallery"] = ("Gallery", pic(30, 30, 170, 110, 10) + pic(208, 30, 78, 110, 10, SKY) + pic(294, 30, 76, 51, 8, DIM) + pic(294, 89, 76, 51, 8)
                + pic(30, 148, 78, 112, 10, DIM) + pic(116, 148, 170, 112, 10, SKY) + pic(294, 148, 76, 112, 10))
B["instagram"] = ("Instagram Feed", f'<rect x="40" y="30" width="34" height="34" rx="10" fill="none" stroke="{W}" stroke-width="3"/><circle cx="57" cy="47" r="8" fill="none" stroke="{W}" stroke-width="3"/>'
                  + dot(66, 38, 2.5, W) + r(86, 36, 110, 9, W, 4) + bars(86, 52, [70], 6, fill=SKY) + btn(280, 34, 80)
                  + "".join(pic(40 + (i % 4) * 82, 80 + (i // 4) * 88, 74, 80, 8, [BLUE, SKY, DIM][i % 3]) for i in range(8)))
B["video"] = ("Video", r(36, 30, 328, 196, PANEL, 14) + pic(36, 30, 328, 196, 14, "#2a4fb0") + dot(200, 128, 34, W)
              + f'<path d="M190 112v32l28-16z" fill="{BLUE}"/>' + r(36, 238, 328, 6, DIM, 3) + r(36, 238, 120, 6, BLUE, 3) + dot(156, 241, 7, W))
B["map"] = ("Map & Location", r(30, 30, 340, 236, "#1c2d5e", 14) + line("M30 120c80-20 140 30 220 0s90-10 120-20", DIM, 10) + line("M150 30c-10 80 20 140 0 236", DIM, 8)
            + line("M30 220c100-10 200 10 340-30", DIM, 6) + f'<path d="M232 66c-20 0-34 15-34 33 0 26 34 55 34 55s34-29 34-55c0-18-14-33-34-33z" fill="{BLUE}"/>'
            + dot(232, 99, 11, W) + panel(52, 170, 150, 74, NAVY, 10) + r(66, 184, 100, 10, W, 5) + bars(66, 204, [110, 80], 6, 13, fill=SKY))
B["safe-embed"] = ("Safe Embed", panel(36, 32, 328, 220, PANEL, 12) + r(36, 32, 328, 28, "#22346a", 12) + "".join(dot(54 + i * 14, 46, 4.5, c) for i, c in enumerate([BLUE, SKY, DIM]))
                   + r(110, 41, 180, 10, NAVY, 5) + line("M150 120l-30 28 30 28M250 120l30 28-30 28M214 108l-28 80", SKY, 5)
                   + f'<path d="M318 184l26 10v18c0 16-12 26-26 32-14-6-26-16-26-32v-18z" fill="{BLUE}"/>' + check(310, 212))
B["html-embed"] = ("HTML Embed", panel(36, 32, 328, 220, "#0a1330", 12) + line("M150 98l-44 44 44 44M250 98l44 44-44 44M218 86l-36 112", BLUE, 8)
                   + bars(56, 214, [70, 0], 7, fill=SKY) + r(136, 214, 110, 7, DIM, 3.5) + r(56, 52, 90, 7, SKY, 3.5) + r(156, 52, 60, 7, DIM, 3.5))


def main():
    os.makedirs(OUT, exist_ok=True)
    for i, (key, (name, body)) in enumerate(B.items()):
        with open(os.path.join(OUT, key + ".svg"), "w", encoding="utf-8", newline="\n") as f:
            f.write(frame(name, body, SPOTS[i % len(SPOTS)]))
    print(f"{len(B)} thumbnails written to {OUT}")


if __name__ == "__main__":
    main()
