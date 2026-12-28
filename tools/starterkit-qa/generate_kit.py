"""Generate the QA starter kit: one page per (component, single change) so every property's effect can be diffed
against that component's baseline page. Writes qa.json (kit) and cases.json (what each page tests)."""
import json, copy, os, re, sys

WORK = os.environ.get("QA_WORK", ".qa-work")
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
dump = json.load(open(f"{WORK}/schema-dump.json"))
lists = json.load(open(f"{WORK}/blocklists.json"))
opts = {}
for line in open(f"{WORK}/datatype-options.txt"):
    m = re.match(r"(.+?) \[(\w+)\]: (.*)$", line.strip())
    if m:
        cfg = json.loads(m.group(3))
        items = cfg.get("items")
        if isinstance(items, str):  # Choice: "v|Label,v2|Label"
            items = [x.split("|")[0] for x in items.split(",")]
        opts[m.group(1)] = items

types = {int(k): v for k, v in dump["types"].items()}
comp = {}
for p, c in dump["comp"]:
    comp.setdefault(c, []).append(p)
by_alias = {v["alias"]: i for i, v in types.items()}


def props(alias):
    i = by_alias[alias]
    out = []
    for p in comp.get(i, []):
        out += [x for x in props(types[p]["alias"])]
    return out + types[i]["props"]


EXISTING_MEDIA = os.environ.get("QA_MEDIA_KEY", "")  # key of any image in the host's media library (backgrounds, Media Source)
YT = "https://www.youtube.com/watch?v=aqz-KE-bpKQ"
VIMEO = "https://vimeo.com/76979871"
LINK = {"label": "QA link", "url": "https://example.com/qa"}
SKIP = {"internalName"}  # editor-only by design

# ---------------------------------------------------------------- values per editor


def kind(p):
    ui = (p["ui"] or p["ed"] or "").split(".")[-1]
    return ui, p["dt"]


def full_value(p, element):
    """Baseline content value: every content field filled."""
    ui, dt = kind(p)
    a = p["alias"]
    if ui == "TextBox":
        return f"QA {a}"
    if ui == "TextArea":
        return "Line one for " + a + "\nLine two" if a == "features" else f"QA {a} paragraph."
    if ui == "Tiptap":
        return f"<p>QA {a} <strong>rich</strong> text.</p>"
    if ui == "HeadingEditor":
        return {"text": f"QA {element} heading"}
    if ui == "MediaPicker":
        if "Multiple" in dt:
            return ["$media:qa-image", "$media:qa-cover"]
        if "Logo" in dt:
            return "$media:qa-logo"
        return "$media:qa-avatar" if a in ("avatar", "photo", "speakerPhoto") else "$media:qa-image"
    if ui == "MultiUrlPicker":
        return [LINK, {"label": "QA link 2", "url": "https://example.com/qa2"}] if "List" in dt else LINK
    if ui == "IconPicker":
        return "star"
    if ui == "Decimal":
        return 42
    if ui == "BlockList":
        return None  # filled by items()
    if ui == "MediaSource":
        return {"kind": "image", "mediaKey": EXISTING_MEDIA}
    if ui == "DocumentPicker":
        return "$page:qa-listing-parent"
    if ui == "Choice":
        return None
    return None  # toggles, dropdowns, integers: default unless mutated


def mutations(p, element):
    """(label, value) single changes for one property. None = remove the field."""
    ui, dt = kind(p)
    a = p["alias"]
    if ui in ("Dropdown", "DropdownChipPicker", "VariantPicker", "Choice", "PageLayoutPicker"):
        return [(f"={o}", o) for o in (opts.get(dt) or [])]
    if ui == "Toggle":
        return [("=false", False)] if "on by default" in dt else [("=true", True)]
    if ui == "Integer":
        lo, hi = (1, 6)
        vals = {"Grid Columns": [1, 2, 4, 6], "UMBFY - Integer": [2, 4], "UMBFY - Number of Items": [1, 6],
                "UMBFY - Rating": [3, 5], "UMBFY - Tab Number": [2], "UMBFY - Results per Page": [2]}
        for k, v in vals.items():
            if k in dt:
                return [(f"={x}", x) for x in v]
        return [("=2", 2)]
    if ui == "HeadingEditor":
        base = full_value(p, element)
        m = []
        for el in ("h1", "h3", "h4", "p"):
            m.append((f".element={el}", {**base, "element": el}))
        m.append((".eyebrow", {**base, "eyebrow": "QA eyebrow"}))
        for pos in ("bottom", "none"):
            m.append((f".eyebrowPosition={pos}", {**base, "eyebrow": "QA eyebrow", "eyebrowPosition": pos}))
        for al in ("center", "end"):
            m.append((f".eyebrowAlign={al}", {**base, "eyebrow": "QA eyebrow", "eyebrowAlign": al}))
        for w in ("s", "l", "d"):
            m.append((f".weight={w}", {**base, "weight": w}))
        for ln in ("top", "bottom", "eyebrow-top", "eyebrow-bottom"):
            m.append((f".line={ln}", {**base, "eyebrow": "QA eyebrow", "line": ln}))
        for lw in ("s", "l"):
            m.append((f".lineWidth={lw}", {**base, "line": "bottom", "lineWidth": lw}))
        return [("(removed)", None)] + m
    if ui == "TypographyPicker":
        T = lambda **k: {"mode": "preset", **k}
        return [(".roleId=type.display-l", T(roleId="type.display-l")), (".roleId=type.body-small", T(roleId="type.body-small")),
                (".element=h4", T(element="h4")), (".element=div", T(element="div")), (".weight=bold", T(weight="bold")),
                (".lineHeight=relaxed", T(lineHeight="relaxed")), (".letterSpacing=wide", T(letterSpacing="wide")),
                (".family=mono", T(family="mono")), (".textTransform=uppercase", T(textTransform="uppercase")),
                (".alignment=center", T(alignment="center")), (".alignment=justify", T(alignment="justify")),
                (".colorTokenId=brand", T(colorTokenId="brand")), (".colorTokenId=scheme.muted", T(colorTokenId="scheme.muted")),
                (".responsive.mobile", T(roleId="type.h2", responsive={"mobile": "type.body"}))]
    if ui == "BackgroundEditor":
        B = lambda **k: {"mode": "preset", **k}
        return [(".scheme=brand", B(kind="scheme", schemeId="brand")), (".scheme=dark", B(kind="scheme", schemeId="dark")),
                (".scheme=light", B(kind="scheme", schemeId="light")),
                (".gradient", B(kind="gradient", gradient={"type": "linear", "from": "brand", "to": "dark", "angle": 135})),
                (".gradient.radial", B(kind="gradient", gradient={"type": "radial", "from": "brand", "to": "dark"})),
                (".media", B(kind="media", mediaKey=EXISTING_MEDIA)),
                (".media+overlay", B(kind="media", mediaKey=EXISTING_MEDIA, overlayTokenId="color.surface.inverse", overlayOpacity=0.6)),
                (".media.fit=contain", B(kind="media", mediaKey=EXISTING_MEDIA, fit="contain")),
                (".media.position=top", B(kind="media", mediaKey=EXISTING_MEDIA, position="top")),
                (".media.mobileMedia", B(kind="media", mediaKey=EXISTING_MEDIA, mobileMediaKey=EXISTING_MEDIA)),
                (".transparent", B(kind="transparent")), (".custom", B(kind="custom", customColor="#ff0066")),
                (".semantic", B(kind="semantic", colorTokenId="color.surface.secondary"))]
    if ui == "SpacingPicker":
        return [(f".preset={x}", {"mode": "preset", "preset": x}) for x in ("none", "compact", "comfortable", "spacious", "extra-spacious")] + \
               [(".customBox", {"mode": "custom", "customBox": {"top": "space.16", "bottom": "space.2", "linked": False}})]
    if ui == "LayoutPicker":
        L = lambda **k: {"mode": "preset", **k}
        return [(f".containerWidth={w}", L(containerWidth=w)) for w in ("narrow", "default", "standard", "wide", "extra-wide", "full")] + \
               [(f".textAlignment={x}", L(textAlignment=x)) for x in ("center", "end")] + \
               [(f".contentAlignment={x}", L(contentAlignment=x)) for x in ("center", "end")]
    if ui == "ResponsiveEditor":
        if "Grid Layout" in dt:
            R = lambda base=None, resp=None: {"base": base or {}, "responsive": resp or {}}
            return [(".columns=2", R({"columns": "2"})), (".columns=5", R({"columns": "5"})), (".gap=large", R({"gap": "large"})),
                    (".gap=none", R({"gap": "none"})), (".align=center", R({"align": "center"})),
                    (".tablet.columns=1", R(resp={"tablet": {"columns": "1"}})), (".mobile.columns=2", R(resp={"mobile": {"columns": "2"}}))]
        return [(f".hide-{d}", {"base": {}, "responsive": {d: {"visibility": "hidden"}}}) for d in ("mobile", "tablet", "desktop")] + \
               [(".mobile.padding=compact", {"base": {}, "responsive": {"mobile": {"padding": "compact"}}})]
    if ui == "ComponentDesigner":
        choices = {"preset": ["card", "outlined", "elevated", "tinted", "inverted"], "border": ["thin", "dashed", "accent"],
                   "radius": ["small", "large"], "shadow": ["subtle", "elevated"], "margin": ["none", "large"],
                   "density": ["compact", "spacious"], "columnGap": ["tight", "loose"],
                   "animation": ["fade", "slide-up", "stagger"], "duration": ["slow"], "delay": ["long"], "easing": ["snappy"],
                   "trigger": ["load"], "hover": ["lift", "scale", "border", "shadow", "color"],
                   "overlap": ["previous", "next", "float"], "overlapSize": ["large"], "overlapMobile": ["off"],
                   "parallax": ["strong"]}
        m = []
        for k, vs in choices.items():
            for v in vs:
                val = {k: v}
                if k in ("duration", "delay", "easing", "trigger"):
                    val["animation"] = "fade"
                if k in ("overlapSize", "overlapMobile"):
                    val["overlap"] = "previous"
                m.append((f".{k}={v}", val))
        return m
    if ui == "ButtonStylePicker":
        V = lambda **k: {"mode": "preset", **k}
        return [(f".variant={v}", V(variant=v)) for v in ("secondary", "outline", "ghost", "text", "destructive", "umbfy-button-default")] + \
               [(".size=large", V(variant="primary", size="large")), (".radiusPreset=pill", V(variant="primary", radiusPreset="pill")),
                (".iconPosition=end", V(variant="primary", iconId="arrow-right", iconPosition="end")),
                (".fullWidthMobile", V(variant="primary", fullWidthMobile=True)), (".colorTokenId", V(variant="primary", colorTokenId="color.accent"))]
    if ui == "TrackingSettings":
        return [(".event", {"eventName": "qa_click", "category": "qa", "label": "QA"})]
    if ui == "MediaSource":
        return [("(removed)", None), (".youtube", {"kind": "youtube", "url": YT}), (".vimeo", {"kind": "vimeo", "url": VIMEO}),
                (".video-file", {"kind": "video", "url": "/media/qa.mp4"})]
    if ui == "NewsletterTarget":
        return []
    # content fields: remove it (baseline has it filled)
    if full_value(p, element) is not None:
        return [("(removed)", None)]
    return []


# ---------------------------------------------------------------- items

ITEM_COUNT = 3


def item_for(alias, n):
    v = {}
    for p in props(alias):
        if p["alias"] in SKIP:
            continue
        val = full_value(p, alias)
        if p["alias"] == "buttons":
            val = [button(1)]
        if val is not None:
            if isinstance(val, str) and val.startswith("QA "):
                val = f"{val} {n}"
            v[p["alias"]] = val
    if alias == "umbfySocialLink":
        v["platformId"] = "linkedin"
    if alias == "umbfyStatisticItem":
        v["value"] = 10 * n
    if alias == "umbfyPricingPlan":
        v["price"] = 9 * n
        v.pop("displayPriceText", None)
        v["currencyCode"] = "USD"
    if alias == "umbfyStatisticItem":
        v.pop("displayText", None)
    return v


def button(n, style="primary"):
    return {"link": {"label": f"QA button {n}", "url": f"https://example.com/b{n}"}, "styleVariant": {"mode": "preset", "variant": style},
            "accessibleLabel": f"QA accessible {n}", "iconKey": "arrow-right", "iconPosition": "end",
            "tracking": {"enabled": True, "eventName": "qa_click", "consentCategory": "analytics"}, "interactionId": f"qa-int-{n}"}


def list_prop_items(p):
    el, settings = lists.get(p["dt"], [(None, None)])[0]
    if el == "umbfyButton":
        return [button(1), button(2, "outline")]
    return [item_for(el, n) for n in range(1, ITEM_COUNT + 1)]


# ---------------------------------------------------------------- page blocks

GRID_BLOCKS = {  # kit short type -> (content alias, settings alias)
    "hero": ("umbfyHero", "umbfyHeroSettings"), "text": ("umbfyTextSection", "umbfyTextSectionSettings"),
    "textImage": ("umbfyContentMedia", "umbfyContentMediaSettings"), "image": ("umbfyImage", "umbfyImageSettings"),
    "faq": ("umbfyFaq", "umbfyFaqSettings"), "tabs": ("umbfyTabs", "umbfyTabsSettings"),
    "schedule": ("umbfySchedule", "umbfyScheduleSettings"), "features": ("umbfyFeatureGrid", "umbfyFeatureGridSettings"),
    "iconList": ("umbfyIconList", "umbfyIconListSettings"), "process": ("umbfyProcess", "umbfyProcessSettings"),
    "cards": ("umbfyCardGrid", "umbfyCardGridSettings"), "caseStudy": ("umbfyCaseStudy", "umbfyCaseStudySettings"),
    "listing": ("umbfyRelatedContent", "umbfyRelatedContentSettings"), "searchResults": ("umbfySearchResults", "umbfySearchResultsSettings"),
    "testimonials": ("umbfyTestimonials", "umbfyTestimonialsSettings"), "stats": ("umbfyStatistics", "umbfyStatisticsSettings"),
    "logos": ("umbfyLogoCloud", "umbfyLogoCloudSettings"), "team": ("umbfyTeam", "umbfyTeamSettings"),
    "cta": ("umbfyCtaBanner", "umbfyCtaBannerSettings"), "pricing": ("umbfyPricing", "umbfyPricingSettings"),
    "countdown": ("umbfyCountdown", "umbfyCountdownSettings"), "contactForm": ("umbfyContactForm", "umbfyContactFormSettings"),
    "newsletter": ("umbfyNewsletterSignup", "umbfyNewsletterSignupSettings"), "gallery": ("umbfyImageGallery", "umbfyImageGallerySettings"),
    "video": ("umbfyVideoEmbed", "umbfyVideoEmbedSettings"), "spacer": ("umbfySpacer", None),
    "section": ("umbfySection", "umbfySectionSettings"), "twoColumns": ("umbfyTwoColumns", "umbfyTwoColumnsSettings"),
    "threeColumns": ("umbfyThreeColumns", "umbfyThreeColumnsSettings"),
}
CONTAINER_FILL = {"section": {"content": [{"type": "text", "heading": {"text": "QA inside"}, "body": "<p>Inside the section.</p>"}]},
                  "twoColumns": {"left": [{"type": "text", "heading": {"text": "QA left"}, "body": "<p>Left.</p>"}],
                                 "right": [{"type": "image", "image": "$media:qa-image", "altText": "QA"}]},
                  "threeColumns": {"first": [{"type": "text", "body": "<p>One.</p>"}], "second": [{"type": "text", "body": "<p>Two.</p>"}],
                                   "third": [{"type": "text", "body": "<p>Three.</p>"}]}}
SPECIAL_CONTENT = {"umbfyNewsletterSignup": {"newsletter": {"provider": "mailchimp", "apiKey": "qa-key-us1", "listId": "qa-list"}}, "umbfyCountdown": {"targetDate": "2030-01-01T09:00:00"}, "umbfyVideoEmbed": {"sourceUrl": YT},
                   "umbfyContactForm": {"recipientEmail": "qa@example.com"}}


def baseline(t):
    content, _ = GRID_BLOCKS[t]
    b = {"type": t}
    for p in props(content):
        if p["alias"] in SKIP:
            continue
        ui, _ = kind(p)
        if ui == "BlockList":
            b[p["alias"]] = list_prop_items(p)
        else:
            v = full_value(p, t)
            if v is not None:
                b[p["alias"]] = v
    b.update(SPECIAL_CONTENT.get(content, {}))
    if t in CONTAINER_FILL:
        b["areas"] = CONTAINER_FILL[t]
    return b


cases = []   # {comp, page, group, prop, change}
pages = {}   # comp -> list of (name, blocks)


def add(t, name, block, group, prop, change):
    if not EXISTING_MEDIA and '"mediaKey": ""' in json.dumps(block):
        return  # no QA_MEDIA_KEY: media-source cases would only test an empty picker
    pages.setdefault(t, []).append((name, [block]))
    cases.append({"comp": t, "page": name, "group": group, "prop": prop, "change": change})


def slug(s):
    s = re.sub(r"[^a-z0-9]+", "-", s.lower()).strip("-")
    return s[:90]


ONLY = set(sys.argv[2].split(",")) if len(sys.argv) > 2 else None
for t, (content, settings) in GRID_BLOCKS.items():
    if ONLY and t not in ONLY:
        continue
    base = baseline(t)
    add(t, f"{t}-base", base, "base", "", "")
    add(t, f"{t}-base-repeat", copy.deepcopy(base), "base", "(determinism)", "same as base")
    # content fields
    for p in props(content):
        if p["alias"] in SKIP:
            continue
        ui, dt = kind(p)
        if ui == "BlockList":
            el, set_alias = lists.get(dt, [(None, None)])[0]
            # list empty
            b = copy.deepcopy(base); b[p["alias"]] = []
            add(t, slug(f"{t}-{p['alias']}-empty"), b, "content", p["alias"], "(empty list)")
            # item fields: remove from every item / mutate every item
            for ip in props(el):
                if ip["alias"] in SKIP:
                    continue
                for label, val in mutations(ip, el):
                    b = copy.deepcopy(base)
                    for it in b[p["alias"]]:
                        if val is None:
                            it.pop(ip["alias"], None)
                        else:
                            it[ip["alias"]] = val
                    add(t, slug(f"{t}-{p['alias']}-{ip['alias']}{label}"), b, "item", f"{p['alias']}[].{ip['alias']}", label)
            if set_alias:
                for sp in props(set_alias):
                    for label, val in mutations(sp, set_alias):
                        if val is None:
                            continue
                        b = copy.deepcopy(base)
                        for it in b[p["alias"]]:
                            it["settings"] = {sp["alias"]: val}
                        add(t, slug(f"{t}-{p['alias']}-set-{sp['alias']}{label}"), b, "item-settings", f"{p['alias']}[].settings.{sp['alias']}", label)
            continue
        for label, val in mutations(p, t):
            b = copy.deepcopy(base)
            if val is None:
                b.pop(p["alias"], None)
            else:
                b[p["alias"]] = val
            add(t, slug(f"{t}-{p['alias']}{label}"), b, "content", p["alias"], label)
    # settings
    if settings:
        for sp in props(settings):
            for label, val in mutations(sp, settings):
                if val is None:
                    continue
                b = copy.deepcopy(base)
                b["settings"] = {sp["alias"]: val}
                add(t, slug(f"{t}-set-{sp['alias']}{label}"), b, "settings", sp["alias"], label)

# de-duplicate page names
seen = {}
for t in pages:
    fixed = []
    for name, blocks in pages[t]:
        n = name; i = 2
        while n in seen:
            n = f"{name}-{i}"; i += 1
        seen[n] = t
        fixed.append((n, blocks))
    pages[t] = fixed
k = 0
for t in pages:
    for name, _ in pages[t]:
        cases[k]["page"] = name; k += 1

blank = json.load(open(os.path.join(REPO, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Kits/blank.json")))
home = copy.deepcopy(blank["home"])
home["name"] = "QA Home"
home["blocks"] = [{"type": "text", "heading": {"text": "QA component lab"}, "body": "<p>Every component, every setting.</p>"}]
home["children"] = copy.deepcopy(blank["home"].get("children", [])) + [{"ref": "qa-listing-parent", "name": "QA Listing Parent", "values": {}, "blocks": [],
                     "children": [{"ref": f"qa-listing-{i}", "name": f"QA listed page {i}", "values": {"metaDescription": f"Listed page {i}."}, "blocks": []} for i in range(1, 4)]}]
for t, plist in pages.items():
    home["children"].append({"ref": f"qa-{t}", "name": f"qa-{t}", "values": {}, "blocks": [],
                             "children": [{"ref": n, "name": n, "values": {}, "blocks": bl} for n, bl in plist]})
kit = {k2: blank[k2] for k2 in blank if k2 not in ("home",)}
kit.update({"id": "qa", "name": "QA Component Lab", "tagline": "Internal test site.", "description": "Every component, variant and setting.",
            "siteName": "QA Lab", "home": home})
kit["media"] = blank["media"] + [{"ref": "qa-image", "template": "hero-studio.svg", "name": "QA image"},
                                 {"ref": "qa-cover", "template": "cover-grid.svg", "name": "QA cover"},
                                 {"ref": "qa-logo", "template": "wordmark.svg", "name": "QA logo", "vars": {"label": "QA Logo"}},
                                 {"ref": "qa-avatar", "template": "avatar-1.svg", "name": "QA avatar"}]
json.dump(kit, open(sys.argv[1], "w"), indent=1)
json.dump(cases, open(f"{WORK}/cases.json", "w"), indent=1)
from collections import Counter
print(len(cases), "pages;", Counter(c["comp"] for c in cases).most_common(8))
print(Counter(c["group"] for c in cases))
