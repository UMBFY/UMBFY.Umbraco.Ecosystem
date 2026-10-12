/**
 * Layout Preview (SK-08.8): turns a Header or Footer Layout (a core Block Grid value, as the backoffice holds it
 * while editing) into a schematic: rows, their zones or columns, and a placeholder for each block. Pure, so it is
 * unit-tested and never depends on Umbraco internals beyond the documented Block Grid value shape.
 */

export type LayoutKind = "header" | "footer";

export interface PreviewItem {
  /** Kind slug for styling, e.g. "logo", "menu"; "custom" for blocks a site added itself. */
  type: string;
  label: string;
  /** Short content hint, e.g. a Links title or the announcement text. */
  detail?: string;
  /** Header only: leaves the bar and appears in the phone menu on phones. */
  inPhoneMenu: boolean;
  /** Hidden with "Hide This Item", or hidden on the device being previewed. */
  hidden: boolean;
  hiddenOn: string[];
}

export interface PreviewZone {
  alias: string;
  label: string;
  items: PreviewItem[];
}

export interface PreviewRow {
  name?: string;
  floating: boolean;
  height: "standard" | "compact" | "tall";
  /** Has its own background; dark when the background is a dark or brand token. */
  tinted: boolean;
  dark: boolean;
  hidden: boolean;
  hiddenOn: string[];
  /** Footer only: how filled columns share the width. */
  widths?: string;
  zones: PreviewZone[];
}

interface BlockType {
  type: string;
  label: string;
}

const HEADER = "a1000001-6667-4000-8000-0000000000";
const FOOTER = "a1000001-6666-4000-8000-0000000000";
const NEWSLETTER = "a1000001-0008-4000-8000-000000000022";

const HEADER_ROW = `${HEADER}10`;
const FOOTER_ROW = `${FOOTER}10`;

const HEADER_ZONES: Record<string, string> = { [`${HEADER}20`]: "start", [`${HEADER}21`]: "center", [`${HEADER}22`]: "end" };
const FOOTER_COLUMNS: Record<string, string> = {
  [`${FOOTER}20`]: "column1",
  [`${FOOTER}21`]: "column2",
  [`${FOOTER}22`]: "column3",
  [`${FOOTER}23`]: "column4",
};

const ZONE_LABELS: Record<string, string> = {
  start: "Start",
  center: "Centre",
  end: "End",
  column1: "Column 1",
  column2: "Column 2",
  column3: "Column 3",
  column4: "Column 4",
};

const HEADER_ITEMS: Record<string, BlockType> = {
  [`${HEADER}30`]: { type: "logo", label: "Logo" },
  [`${HEADER}31`]: { type: "menu", label: "Menu" },
  [`${HEADER}32`]: { type: "links", label: "Links" },
  [`${HEADER}33`]: { type: "buttons", label: "Buttons" },
  [`${HEADER}34`]: { type: "contact", label: "Contact" },
  [`${HEADER}35`]: { type: "social", label: "Social" },
  [`${HEADER}36`]: { type: "text", label: "Text" },
  [`${HEADER}37`]: { type: "search", label: "Search" },
  [`${HEADER}38`]: { type: "languages", label: "Languages" },
};

const FOOTER_ITEMS: Record<string, BlockType> = {
  [`${FOOTER}30`]: { type: "logo", label: "Logo & Tagline" },
  [`${FOOTER}31`]: { type: "links", label: "Links" },
  [`${FOOTER}32`]: { type: "contact", label: "Contact" },
  [`${FOOTER}33`]: { type: "social", label: "Social" },
  [`${FOOTER}34`]: { type: "text", label: "Text" },
  [`${FOOTER}35`]: { type: "buttons", label: "Buttons" },
  [`${FOOTER}36`]: { type: "image", label: "Image" },
  [`${FOOTER}37`]: { type: "legal", label: "Copyright & Legal" },
  [NEWSLETTER]: { type: "newsletter", label: "Newsletter" },
};

type Json = Record<string, unknown>;

const isObject = (v: unknown): v is Json => typeof v === "object" && v !== null && !Array.isArray(v);
const lower = (v: unknown): string => (typeof v === "string" ? v.toLowerCase() : "");

/** A stored value may be an object or a JSON string (as saved by the server). */
function parse(raw: unknown): unknown {
  if (typeof raw !== "string") return raw;
  const text = raw.trim();
  if (!text.startsWith("{") && !text.startsWith("[")) return raw;
  try {
    return JSON.parse(text);
  } catch {
    return raw;
  }
}

/** Element values by alias: `values: [{ alias, value }]` (current) or a plain map. */
function valuesOf(element: Json | undefined): Json {
  if (!element) return {};
  const values = element.values;
  if (Array.isArray(values)) {
    const map: Json = {};
    for (const v of values) {
      if (isObject(v) && typeof v.alias === "string") map[v.alias] = v.value;
    }
    return map;
  }
  return isObject(values) ? values : {};
}

/** Dropdown values are ids, held as an array or a JSON array string. */
export function choice(raw: unknown): string | undefined {
  const value = parse(raw);
  if (Array.isArray(value)) return typeof value[0] === "string" ? value[0] : undefined;
  return typeof value === "string" && value.length > 0 ? value : undefined;
}

export function toggle(raw: unknown, fallback: boolean): boolean {
  if (raw === undefined || raw === null || raw === "") return fallback;
  if (typeof raw === "boolean") return raw;
  if (typeof raw === "number") return raw !== 0;
  const text = lower(raw);
  return text === "1" || text === "true";
}

/** Devices a block is hidden on (Visibility editor: `{ responsive: { mobile: { visibility: "hidden" } } }`). */
function hiddenOn(raw: unknown): string[] {
  const value = parse(raw);
  const responsive = isObject(value) && isObject(value.responsive) ? value.responsive : undefined;
  if (!responsive) return [];
  return Object.entries(responsive)
    .filter(([, v]) => isObject(v) && lower(v.visibility) === "hidden")
    .map(([breakpoint]) => (breakpoint === "mobile" ? "phone" : breakpoint));
}

function background(raw: unknown): { tinted: boolean; dark: boolean } {
  const value = parse(raw);
  if (!isObject(value)) return { tinted: false, dark: false };
  const token = lower(value.colorTokenId ?? value.tokenId);
  const tinted = token.length > 0 || typeof value.imageKey === "string" || typeof value.image === "string" || typeof value.color === "string";
  return { tinted, dark: /inverse|primary|dark|brand/.test(token) || typeof value.imageKey === "string" };
}

function text(raw: unknown, max = 40): string | undefined {
  if (typeof raw !== "string") return undefined;
  const plain = raw.replace(/<[^>]*>/g, " ").replace(/\s+/g, " ").trim();
  if (!plain) return undefined;
  return plain.length > max ? `${plain.slice(0, max - 1)}…` : plain;
}

function count(raw: unknown): number {
  const value = parse(raw);
  if (Array.isArray(value)) return value.length;
  if (isObject(value) && Array.isArray(value.contentData)) return value.contentData.length;
  return 0;
}

function detailFor(type: string, values: Json, kind: LayoutKind): string | undefined {
  switch (type) {
    case "menu":
      return values.menu ? "Chosen menu" : "Website menu";
    case "links": {
      const title = kind === "footer" ? text(values.title, 24) : undefined;
      if (title) return title;
      if (values.menu) return "From a menu";
      const n = count(values.links);
      return n > 0 ? `${n} link${n === 1 ? "" : "s"}` : undefined;
    }
    case "buttons": {
      const n = count(values.buttons);
      return n > 0 ? `${n} button${n === 1 ? "" : "s"}` : undefined;
    }
    case "text":
      return text(values.text) ?? text(values.title);
    case "contact":
      return kind === "header" ? undefined : text(values.title, 24);
    case "search":
      return values.resultsPage ? (choice(values.style) === "button" ? "Search button" : "Search box") : "No results page";
    case "languages":
      return choice(values.style) === "menu" ? "Dropdown" : "Side by side";
    default:
      return undefined;
  }
}

/** The schematic of a Header or Footer Layout value; empty when there is no row. */
export function toPreview(raw: unknown, kind: LayoutKind): PreviewRow[] {
  const value = parse(raw);
  if (!isObject(value)) return [];
  const layout = isObject(value.layout) ? value.layout["Umbraco.BlockGrid"] : undefined;
  if (!Array.isArray(layout)) return [];

  const content = new Map<string, Json>();
  const settings = new Map<string, Json>();
  for (const [list, map] of [
    [value.contentData, content],
    [value.settingsData, settings],
  ] as const) {
    if (!Array.isArray(list)) continue;
    for (const element of list) {
      if (isObject(element) && typeof element.key === "string") map.set(element.key.toLowerCase(), element);
    }
  }

  const rowKey = kind === "header" ? HEADER_ROW : FOOTER_ROW;
  const zoneMap = kind === "header" ? HEADER_ZONES : FOOTER_COLUMNS;
  const zoneOrder = kind === "header" ? ["start", "center", "end"] : ["column1", "column2", "column3", "column4"];
  const itemTypes = kind === "header" ? HEADER_ITEMS : FOOTER_ITEMS;
  const keyOf = (v: unknown) => (typeof v === "string" ? v.toLowerCase() : "");

  const rows: PreviewRow[] = [];
  for (const entry of layout) {
    if (!isObject(entry)) continue;
    const rowContent = content.get(keyOf(entry.contentKey));
    if (!rowContent || keyOf(rowContent.contentTypeKey) !== rowKey) continue;
    const rowValues = valuesOf(rowContent);
    const rowSettings = valuesOf(settings.get(keyOf(entry.settingsKey)));
    const look = background(rowSettings.background);
    const height = choice(rowSettings.height);

    const zones: PreviewZone[] = zoneOrder.map((alias) => ({ alias, label: ZONE_LABELS[alias], items: [] }));
    for (const area of Array.isArray(entry.areas) ? entry.areas : []) {
      if (!isObject(area)) continue;
      const zone = zones.find((z) => z.alias === zoneMap[keyOf(area.key)]);
      if (!zone || !Array.isArray(area.items)) continue;
      for (const item of area.items) {
        if (!isObject(item)) continue;
        const element = content.get(keyOf(item.contentKey));
        if (!element) continue;
        const known = itemTypes[keyOf(element.contentTypeKey)];
        const values = valuesOf(element);
        const itemSettings = valuesOf(settings.get(keyOf(item.settingsKey)));
        const type = known?.type ?? "custom";
        zone.items.push({
          type,
          label: known?.label ?? "Custom block",
          detail: detailFor(type, values, kind),
          // The logo never moves into the phone menu; a menu always does (the main one leaves its button behind).
          inPhoneMenu: kind === "header" && type !== "logo" && (type === "menu" || toggle(itemSettings.inPhoneMenu, true)),
          hidden: toggle(itemSettings.hideBlock, false),
          hiddenOn: hiddenOn(itemSettings.responsive),
        });
      }
    }

    rows.push({
      name: text(rowValues.internalName, 30),
      floating: kind === "header" && choice(rowSettings.shape) === "floating",
      height: height === "compact" || height === "tall" ? height : "standard",
      tinted: look.tinted,
      dark: look.dark,
      hidden: toggle(rowSettings.hideBlock, false),
      hiddenOn: hiddenOn(rowSettings.responsive),
      widths: kind === "footer" ? choice(rowSettings.columnWidths) ?? "equal" : undefined,
      zones: kind === "footer" ? zones.filter((z) => z.items.length > 0) : zones,
    });
  }

  return rows;
}

/**
 * Header on phones: which blocks stay in each row's bar and what the phone menu holds (main menu first, then the
 * other moved blocks in order). Rows with nothing left in the bar are hidden, as on the website.
 */
export function phoneView(rows: PreviewRow[]): { rows: PreviewRow[]; menu: PreviewItem[] } {
  const menu: PreviewItem[] = [];
  let primary: PreviewItem | undefined;
  const out = rows
    .filter((r) => !r.hidden && !r.hiddenOn.includes("phone"))
    .map((row) => ({
      ...row,
      zones: row.zones.map((zone) => ({
        ...zone,
        items: zone.items.flatMap((item) => {
          if (item.hidden || item.hiddenOn.includes("phone")) return [];
          if (item.type === "menu" && !primary) {
            primary = item;
            return [{ ...item, label: "☰ Menu", detail: undefined, inPhoneMenu: false }];
          }
          if (item.inPhoneMenu) {
            menu.push(item);
            return [];
          }
          return [item];
        }),
      })),
    }))
    .filter((row) => row.zones.some((z) => z.items.length > 0));
  return { rows: out, menu: primary ? [primary, ...menu] : menu };
}
