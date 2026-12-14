import { UMBFY_COMPONENT_VARIANTS, UMBFY_VARIANTS } from "./variants.generated.js";

export type VariantLayout = "stack" | "center" | "split-left" | "split-right" | "grid" | "background" | "compact" | "statement" | "showcase" | "form" | "strip" | "featured" | "list" | "outlined" | "stack-bottom" | "overlap" | "edge-right" | "edge-left" | "contained" | "lead-row" | "carousel" | "masonry" | "spotlight" | "table" | "rows" | "columns"
  | "accordion" | "accordion-columns" | "accordion-split" | "numbered" | "tabs-underline" | "tabs-side" | "tabs-pills" | "tabs-boxed" | "tabs-segmented"
  | "stats-grid" | "stats-row" | "stats-cards" | "stats-band" | "stats-divided" | "stats-split"
  | "logos-grid" | "logos-row" | "logos-bordered" | "logos-faded" | "logos-marquee" | "logos-tiles" | "logos-split"
  | "team-grid" | "team-cards" | "team-featured" | "team-compact" | "team-round" | "team-list" | "team-split"
  | "steps-list" | "steps-row" | "steps-timeline" | "steps-cards" | "steps-icons" | "steps-zigzag" | "steps-split"
  | "work-grid" | "work-featured" | "work-rows" | "work-compact" | "work-overlay" | "work-carousel"
  | "pages-cards" | "pages-compact" | "pages-list" | "pages-featured" | "pages-titles"
  | "gallery-grid" | "gallery-masonry" | "gallery-featured" | "gallery-carousel" | "gallery-mosaic"
  | "video-wide" | "video-centred" | "video-text" | "video-first"
  | "icons-list" | "icons-columns" | "icons-chips" | "icons-check" | "icons-grid" | "icons-divided" | "icons-split"
  | "timer-large" | "timer-inline" | "timer-cards" | "timer-minimal" | "timer-banner" | "timer-split"
  | "agenda-list" | "agenda-tabs" | "agenda-cards" | "agenda-compact" | "agenda-timeline"
  | "text-standard" | "text-centred" | "text-narrow" | "text-beside" | "text-columns" | "text-highlight"
  | "map-split" | "map-first" | "map-banner" | "map-card" | "map-stacked" | "map-only"
  | "embed-centred" | "embed-wide" | "embed-beside"
  | "code-dark" | "code-light" | "code-beside";

export interface VariantDescription {
  id: string;
  name: string;
  description: string;
  layout: VariantLayout;
}

/** Thumbnails that differ from the id-based guess for one component. */
const COMPONENT_LAYOUTS: Readonly<Record<string, Readonly<Record<string, VariantLayout>>>> = {
  "umbfy.component.cta-banner": { horizontal: "strip" },
  "umbfy.component.text-section": {
    default: "text-standard",
    centered: "text-centred",
    narrow: "text-narrow",
    split: "text-beside",
    columns: "text-columns",
    highlight: "text-highlight",
  },
  "umbfy.component.feature-grid": { bordered: "outlined", minimal: "list", "featured-first": "featured" },
  "umbfy.component.testimonials": {
    grid: "grid",
    single: "center",
    highlighted: "lead-row",
    "featured-card": "outlined",
    carousel: "carousel",
    masonry: "masonry",
    split: "split-right",
    minimal: "list",
  },
  "umbfy.component.faq-accordion": {
    "single-column": "accordion",
    "two-column": "accordion-columns",
    bordered: "rows",
    minimal: "compact",
    split: "accordion-split",
    numbered: "numbered",
  },
  "umbfy.component.team": {
    grid: "team-grid",
    cards: "team-cards",
    featured: "team-featured",
    compact: "team-compact",
    circle: "team-round",
    list: "team-list",
    split: "team-split",
  },
  "umbfy.component.process": {
    numbered: "steps-list",
    horizontal: "steps-row",
    vertical: "steps-timeline",
    cards: "steps-cards",
    icons: "steps-icons",
    alternating: "steps-zigzag",
    split: "steps-split",
  },
  "umbfy.component.case-study": {
    grid: "work-grid",
    featured: "work-featured",
    alternating: "work-rows",
    compact: "work-compact",
    overlay: "work-overlay",
    carousel: "work-carousel",
  },
  "umbfy.component.related-content": {
    standard: "pages-cards",
    compact: "pages-compact",
    list: "pages-list",
    featured: "pages-featured",
    minimal: "pages-titles",
  },
  "umbfy.component.image-gallery": {
    grid: "gallery-grid",
    masonry: "gallery-masonry",
    featured: "gallery-featured",
    carousel: "gallery-carousel",
    mosaic: "gallery-mosaic",
  },
  "umbfy.component.instagram-feed": {
    grid: "gallery-grid",
    carousel: "gallery-carousel",
    masonry: "gallery-masonry",
  },
  "umbfy.component.video-embed": {
    responsive: "video-wide",
    contained: "video-centred",
    split: "video-text",
    "split-reverse": "video-first",
  },
  "umbfy.component.icon-list": {
    vertical: "icons-list",
    "two-column": "icons-columns",
    inline: "icons-chips",
    checklist: "icons-check",
    grid: "icons-grid",
    divided: "icons-divided",
    split: "icons-split",
  },
  "umbfy.component.countdown": {
    stacked: "timer-large",
    inline: "timer-inline",
    cards: "timer-cards",
    minimal: "timer-minimal",
    banner: "timer-banner",
    split: "timer-split",
  },
  "umbfy.component.map": {
    split: "map-split",
    "split-reverse": "map-first",
    banner: "map-banner",
    overlay: "map-card",
    stacked: "map-stacked",
    "map-only": "map-only",
  },
  "umbfy.component.embed": { contained: "embed-centred", wide: "embed-wide", split: "embed-beside" },
  "umbfy.component.html-embed": { contained: "embed-centred", wide: "embed-wide", split: "embed-beside" },
  "umbfy.component.site-map": { tree: "pages-titles", sections: "icons-columns", inline: "icons-chips" },
  "umbfy.component.code": { dark: "code-dark", light: "code-light", split: "code-beside" },
  "umbfy.component.schedule": {
    list: "agenda-list",
    days: "agenda-tabs",
    cards: "agenda-cards",
    compact: "agenda-compact",
    timeline: "agenda-timeline",
  },
  "umbfy.component.logo-cloud": {
    "static-grid": "logos-grid",
    "inline-row": "logos-row",
    bordered: "logos-bordered",
    muted: "logos-faded",
    marquee: "logos-marquee",
    cards: "logos-tiles",
    split: "logos-split",
  },
  "umbfy.component.statistics": {
    grid: "stats-grid",
    inline: "stats-row",
    cards: "stats-cards",
    highlighted: "stats-band",
    divided: "stats-divided",
    split: "stats-split",
  },
  "umbfy.component.tabs": {
    horizontal: "tabs-underline",
    vertical: "tabs-side",
    pills: "tabs-pills",
    boxed: "tabs-boxed",
    segmented: "tabs-segmented",
  },
  "umbfy.component.pricing-table": {
    "three-plans": "outlined",
    "two-plans": "spotlight",
    comparison: "table",
    compact: "rows",
    single: "form",
    minimal: "columns",
  },
  "umbfy.component.content-media": {
    "image-right": "split-left",
    "image-left": "split-right",
    "image-top": "showcase",
    "image-bottom": "stack-bottom",
    overlapping: "overlap",
    contained: "contained",
    "split-screen-right": "edge-right",
    "split-screen-left": "edge-left",
    background: "background",
  },
};

/**
 * The component a style picker belongs to: the one whose styles are exactly the data type's items (the installer
 * writes them from the registry). Undefined when none or several match, so shared wording is used instead.
 */
export function componentFor(items: readonly string[]): string | undefined {
  const wanted = [...items].sort().join("|");
  const matches = Object.entries(UMBFY_COMPONENT_VARIANTS)
    .filter(([, variants]) => variants.map((v) => v.id).sort().join("|") === wanted)
    .map(([id]) => id);
  return matches.length === 1 ? matches[0] : undefined;
}

/** Schematic used by the picker thumbnail, derived from the variant id. */
export function layoutFor(id: string, component?: string): VariantLayout {
  const own = component ? COMPONENT_LAYOUTS[component]?.[id] : undefined;
  if (own) return own;
  if (id === "showcase") return "showcase";
  if (id === "split-form") return "form";
  if (/background|campaign/.test(id)) return "background";
  if (id === "agency") return "statement";
  if (/^(split-right|image-left)$/.test(id)) return "split-right";
  if (/^(split-left|image-right|split|image-side|horizontal)$/.test(id)) return "split-left";
  if (/center|centered/.test(id)) return "center";
  if (/compact|minimal|simple/.test(id)) return "compact";
  if (/grid|bordered|icon-top|icon-left|standard|image-top|featured|multi-column|cards|carousel|corporate|product/.test(id)) return "grid";
  return "stack";
}

/** Friendly name/description for a variant id, in the component's own words when known (falls back to a humanised id). */
/** A layout a developer registered: the name and line they gave it, from the data type's configuration. */
export interface RegisteredVariant {
  id: string;
  name: string;
  description?: string;
}

/** Reads the `customVariants` the schema installer writes onto a style picker's data type. */
export function registeredVariants(raw: unknown): RegisteredVariant[] {
  const list = typeof raw === "string" ? safeParse(raw) : raw;
  if (!Array.isArray(list)) return [];
  return list.filter(
    (v): v is RegisteredVariant =>
      !!v && typeof (v as RegisteredVariant).id === "string" && typeof (v as RegisteredVariant).name === "string",
  );
}

function safeParse(raw: string): unknown {
  try {
    return JSON.parse(raw);
  } catch {
    return undefined;
  }
}

export function describeVariant(id: string, component?: string, registered?: readonly RegisteredVariant[]): VariantDescription {
  const own = registered?.find((v) => v.id === id);
  if (own) return { id, name: own.name, description: own.description ?? "", layout: layoutFor(id, component) };

  const known = (component ? UMBFY_COMPONENT_VARIANTS[component]?.find((v) => v.id === id) : undefined) ?? UMBFY_VARIANTS[id];
  if (known) return { id, name: known.name, description: known.description, layout: layoutFor(id, component) };

  // #438: a layout a developer registered is namespaced, vendor.name. The vendor is who added it, not what it
  // looks like, so the name comes from the second half and the vendor goes in the line underneath.
  const dot = id.indexOf(".");
  const label = dot > 0 ? id.slice(dot + 1) : id;
  const name = label.replace(/[-_]+/g, " ").replace(/^\w/, (c) => c.toUpperCase());
  return { id, name, description: dot > 0 ? `Added by ${id.slice(0, dot)}` : "", layout: layoutFor(id, component) };
}
