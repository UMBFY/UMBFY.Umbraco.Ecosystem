"""Fetch every QA page, diff its <main> against the component baseline, classify each single change."""
import json, re, subprocess, sys, os, concurrent.futures as cf, difflib, collections

WORK = os.environ.get("QA_WORK", ".qa-work")
HOST = os.environ.get("QA_HOST", "qa.test:5080")
ORIGIN = os.environ.get("QA_ORIGIN", "http://127.0.0.1:5080")
OUT = f"{WORK}/pages"
os.makedirs(OUT, exist_ok=True)
cases = json.load(open(f"{WORK}/cases.json"))


def get(path):
    r = subprocess.run(["curl", "-s", "-m", "60", "-H", f"Host: {HOST}", f"{ORIGIN}{path}", "-w", "\n__CODE__%{http_code}"],
                       capture_output=True, text=True)
    body, _, code = r.stdout.rpartition("\n__CODE__")
    return code, body


def seg(name):
    return re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")


def fetch(c):
    path = f"/qa-{seg(c['comp'])}/{seg(c['page'])}/" + ("?q=listed" if c["comp"] == "searchResults" else "")
    f = f"{OUT}/{c['page']}.html"
    if os.path.exists(f) and "--refetch" not in sys.argv:
        return c["page"], "200", open(f).read()
    code, body = get(path)
    open(f, "w").write(body)
    return c["page"], code, body


GUID = r"[0-9a-f]{8}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{12}"


def main_of(html, page=""):
    m = re.search(r"<main\b[^>]*>(.*)</main>", html, re.S)
    s = m.group(1) if m else ""
    if page:
        s = s.replace(page, "PAGE").replace(seg(page), "PAGE")
    s = re.sub(r"\bb[0-9a-f]{10}\b", "RID", s)
    s = re.sub(r'(data-umbfy-countdown-[a-z]+[^>]*>)\s*\d+', r"\1N", s)
    s = re.sub(r'(umbfy-countdown__value[^>]*>)\s*\d+', r"\1N", s)
    s = re.sub(r'name="__RequestVerificationToken"[^>]*', "TOKEN", s)
    s = re.sub(r'value="CfDJ[^"]*"', 'value="TOKEN"', s)
    s = re.sub(GUID, "GUID", s, flags=re.I)
    s = re.sub(r"\b(umbfy-[a-z-]+-)[0-9a-f]{6,}\b", r"\1HEX", s)
    s = re.sub(r'(src|href|srcset)="[^"]*?/media/[^"]*"', r'\1="MEDIA"', s)
    return s


def tags(s):
    return [t.strip() for t in re.split(r"(?=<)|(?<=>)", s) if t.strip()]


def classes(s):
    out = set()
    for m in re.finditer(r'class="([^"]*)"', s):
        out.update(m.group(1).split())
    return out


def attrs(s):
    return set(re.findall(r'\s(data-[a-z0-9-]+|aria-[a-z-]+|role|style|hidden|open|loading|target|rel|id)=', s))


results = {}
with cf.ThreadPoolExecutor(12) as ex:
    pages = {p: (code, body) for p, code, body in ex.map(fetch, cases)}

# Everything a class could be styled or scripted by: site CSS, the theme CSS of the QA site, inline <style>, scripts.
css_urls = set(); js_urls = set()
for p, (code, body) in list(pages.items())[:400]:
    css_urls.update(re.findall(r'<link[^>]+href="(/[^"]+\.css[^"]*)"', body))
    js_urls.update(re.findall(r'<script[^>]+src="(/[^"]+\.js[^"]*)"', body))
style_text = ""
for u in sorted(css_urls):
    style_text += get(u)[1]
script_text = ""
for u in sorted(js_urls):
    script_text += get(u)[1]
inline_css = {p: "".join(re.findall(r"<style[^>]*>(.*?)</style>", b, re.S)) for p, (c, b) in pages.items()}


RULES = None


def styled(cls, page, comp=None):
    """A class counts as styled when a rule uses it. Variant classes must be targeted for this component."""
    global RULES
    if RULES is None:
        RULES = [r.strip() for r in re.findall(r"([^{}]+)\{", style_text)]
    pat = re.compile(r"\." + re.escape(cls) + r"(?![\w-])")
    if pat.search(inline_css.get(page, "")):
        return True
    hits = [r for r in RULES if pat.search(r)]
    if cls.startswith("umbfy-component--variant-") and comp:
        kinds = COMP_KIND.get(comp, [comp])
        return any(any(("umbfy-component--" + k) in r or ("umbfy-" + k + "__") in r or ("umbfy-" + k + " ") in r + " " for k in kinds) for r in hits)
    return bool(hits)


COMP_KIND = {"cards": ["card-grid", "card"], "features": ["feature-grid"], "textImage": ["content-media"], "cta": ["cta-banner"],
             "faq": ["faq"], "testimonials": ["testimonials"], "stats": ["statistics"], "logos": ["logo-cloud"], "pricing": ["pricing"],
             "gallery": ["image-gallery", "gallery"], "iconList": ["icon-list"], "listing": ["related-content", "card-grid", "card"],
             "video": ["video-embed", "video"], "tabs": ["tabs"], "team": ["team"], "process": ["process"], "countdown": ["countdown"],
             "schedule": ["schedule"], "caseStudy": ["case-study"], "hero": ["hero"], "text": ["text-section"],
             "contactForm": ["contact-form"], "newsletter": ["newsletter"]}


def scripted(token):
    return token in script_text


base_main = {}
for c in cases:
    if c["group"] == "base" and c["prop"] == "":
        base_main[c["comp"]] = main_of(pages[c["page"]][1], c["page"])

rows = []
for c in cases:
    code, body = pages[c["page"]]
    m = main_of(body, c["page"])
    b = base_main.get(c["comp"], "")
    v = {"verdict": None, "detail": ""}
    if code != "200":
        v = {"verdict": "ERROR", "detail": f"HTTP {code}"}
    elif not m.strip():
        v = {"verdict": "WORKS" if c["prop"] == "hideBlock" else "EMPTY", "detail": "main is empty"}
    elif m == b:
        v = {"verdict": "NO EFFECT", "detail": ""}
    else:
        tb, tc = tags(b), tags(m)
        diff = [d for d in difflib.unified_diff(tb, tc, lineterm="", n=0) if d[:1] in "+-" and d[:3] not in ("+++", "---")]
        added = classes(m) - classes(b)
        removed = classes(b) - classes(m)
        # strip class attributes and compare again: anything else (text, tags, style, other attributes) is a real change
        strip = lambda s: re.sub(r'\sclass="[^"]*"', "", s)
        other = strip(m) != strip(b)
        if other:
            # attribute-only (data-*) changes count only if scripts or CSS use them
            s1, s2 = re.sub(r'\s(data-[a-z0-9-]+)="[^"]*"', r" \1", strip(b)), re.sub(r'\s(data-[a-z0-9-]+)="[^"]*"', r" \1", strip(m))
            data_only = s1 == s2 or (re.sub(r'\sdata-[a-z0-9-]+(="[^"]*")?', "", strip(b)) == re.sub(r'\sdata-[a-z0-9-]+(="[^"]*")?', "", strip(m)))
            if data_only:
                datas = set(re.findall(r'(data-[a-z0-9-]+)="([^"]*)"', m)) - set(re.findall(r'(data-[a-z0-9-]+)="([^"]*)"', b))
                used = [f"{k}={val}" for k, val in datas if scripted(k) or (f"[{k}" in style_text)]
                if used or any(styled(x, c["page"]) for x in added):
                    v = {"verdict": "WORKS", "detail": "data attr: " + ", ".join(sorted(used))[:200]}
                else:
                    v = {"verdict": "CLASS ONLY, NO CSS", "detail": "attrs " + ", ".join(sorted(f"{k}={val}" for k, val in datas))[:200] + " classes " + " ".join(sorted(added))[:200]}
            else:
                v = {"verdict": "WORKS", "detail": "; ".join(diff[:4])[:400]}
        else:
            live = [x for x in added if styled(x, c["page"], c["comp"]) or scripted(x)]
            dead = [x for x in added if x not in live]
            gone = [x for x in removed if styled(x, c["page"], c["comp"])]
            if live or gone:
                v = {"verdict": "WORKS", "detail": "+" + " +".join(sorted(live)) + (" -" + " -".join(sorted(gone)) if gone else "") + (" (unstyled: " + " ".join(sorted(dead)) + ")" if dead else "")}
            else:
                v = {"verdict": "CLASS ONLY, NO CSS", "detail": ("+" + " +".join(sorted(added)) if added else "") + (" -" + " -".join(sorted(removed)) if removed else "")}
    rows.append({**c, **v})

json.dump(rows, open(f"{WORK}/results.json", "w"), indent=1)
cnt = collections.Counter(r["verdict"] for r in rows)
print(cnt)
