import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

/** One readability check of a colour scheme (WCAG 2.x contrast). */
export interface DesignContrast {
  pair: "text" | "muted" | "link" | "border" | string;
  ratio: number;
  required: number;
  passes: boolean;
  blocking: boolean;
}

/** A colour scheme of the theme: a background and the colours that read on it. */
export interface DesignScheme {
  id: string;
  name: string;
  builtIn: boolean;
  background: string;
  foreground: string;
  muted: string;
  link: string;
  border: string;
  hover: string;
  checks: DesignContrast[];
}

export interface DesignButtonStyle {
  id: string;
  name: string;
  builtIn: boolean;
  base: "solid" | "outline" | "ghost" | "link" | string;
  scheme?: string | null;
  /** V1 issue #434: the style's colours resolved to real CSS values, resting and on hover. */
  preview?: DesignButtonPreview | null;
}

/** A button style's resolved colours. Null or absent means the derived colour is used. */
export interface DesignButtonPreview {
  background?: string | null;
  text?: string | null;
  border?: string | null;
  hoverBackground?: string | null;
  hoverText?: string | null;
  hoverBorder?: string | null;
}

export interface DesignTextPreset {
  id: string;
  name: string;
  roleId: string;
  group: string;
  size?: string | null;
  weight?: string | null;
  lineHeight?: string | null;
  letterSpacing?: string | null;
  textTransform?: string | null;
  builtIn?: boolean;
  baseRoleId?: string | null;
  schemeId?: string | null;
  gradientFrom?: string | null;
  gradientTo?: string | null;
  gradientAngle?: number | null;
}

/** A section style's resolved colours. Null or absent means "whatever the page already uses". */
export interface DesignStylePreview {
  background?: string | null;
  heading?: string | null;
  text?: string | null;
  muted?: string | null;
  eyebrow?: string | null;
  link?: string | null;
  linkHover?: string | null;
  border?: string | null;
  highlight?: string | null;
  highlightText?: string | null;
}

/** A band style of the theme (Theme, Sections tab): its colours and frame. */
export interface DesignSectionStyle {
  id: string;
  name: string;
  builtIn: boolean;
  scheme?: string | null;
  isDefault: boolean;
  padding?: string | null;
  radius?: string | null;
  shadow?: string | null;
  border?: string | null;
  align?: string | null;
  gradientFrom?: string | null;
  gradientTo?: string | null;
  gradientAngle?: number | null;
  /** V1 issue #434: the style's colours resolved to real CSS values, for a live preview. */
  preview?: DesignStylePreview | null;
}

/** What the design editors can offer for the theme of the document being edited (SK-08.12). */
export interface DesignPalette {
  themeKey?: string | null;
  themeName: string;
  schemes: DesignScheme[];
  buttonStyles: DesignButtonStyle[];
  textPresets: DesignTextPreset[];
  headingFont: string;
  bodyFont: string;
  sectionStyles?: DesignSectionStyle[];
  /** V1 issue #434: the theme's Font Library, for fields that name one of its faces. */
  fonts?: DesignLibraryFont[];
}

/** One font in a theme's Font Library. */
export interface DesignLibraryFont {
  id: string;
  name: string;
  /** The CSS font-family value, so a picker can draw the face in itself. */
  stack: string;
  style: string;
  weight: number;
}

const GUID = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i;

/**
 * The document a design editor belongs to. Block settings open in a block workspace whose unique is the block,
 * so prefer a document workspace, then the document id in the backoffice address (…/document/edit/{key}).
 */
export function documentKeyFrom(
  workspace: { entityType?: string; unique?: string | null } | undefined,
  pathname: string,
): string | undefined {
  if (workspace?.entityType === "document" && workspace.unique && GUID.test(workspace.unique)) {
    return workspace.unique.toLowerCase();
  }

  const match = /\/document\/(?:edit\/)?([0-9a-f-]{36})/i.exec(pathname);
  return match && GUID.test(match[1]) ? match[1].toLowerCase() : undefined;
}

/**
 * How long a fetched palette is shared. Long enough for every picker on one screen to share one request, short
 * enough that a theme saved a moment ago shows in the next editor opened (0.105: entries used to live until the
 * backoffice was reloaded, so saved button and section styles looked unchanged).
 */
export const PALETTE_TTL_MS = 5000;

const cache = new Map<string, Promise<DesignPalette>>();
const stamps = new Map<string, number>();

function fresh(map: Map<string, Promise<DesignPalette>>, key: string): Promise<DesignPalette> | undefined {
  const at = stamps.get(key);
  if (at === undefined || Date.now() - at > PALETTE_TTL_MS) {
    map.delete(key);
    return undefined;
  }
  return map.get(key);
}

/** The design palette for a document (or the default theme), shared by every editor on the page. */
export function loadDesignPalette(
  getConfig: StarterKitAuthConfigProvider,
  documentKey: string | undefined,
): Promise<DesignPalette> {
  const key = documentKey ?? "";
  let pending = fresh(cache, key);
  if (!pending) {
    const query = documentKey ? `?documentKey=${encodeURIComponent(documentKey)}` : "";
    pending = starterKitFetch<DesignPalette>(getConfig, `design/palette${query}`).catch((error: unknown) => {
      cache.delete(key);
      throw error;
    });
    cache.set(key, pending);
    stamps.set(key, Date.now());
  }

  return pending;
}

const draftCache = new Map<string, Promise<DesignPalette>>();

/**
 * 0.105: the palette as it would be with the theme's colour fields as they stand on the open draft. One request
 * per distinct set of colours, shared by every picker on the page; nothing is stored on the server.
 */
export function loadDraftDesignPalette(
  getConfig: StarterKitAuthConfigProvider,
  documentKey: string,
  colors: Record<string, string>,
): Promise<DesignPalette> {
  const body = JSON.stringify({ documentKey, colors });
  let pending = fresh(draftCache, body);
  if (!pending) {
    pending = starterKitFetch<DesignPalette>(getConfig, "design/palette/draft", {
      method: "POST",
      body,
      headers: { "Content-Type": "application/json" },
    }).catch((error: unknown) => {
      draftCache.delete(body);
      throw error;
    });
    draftCache.set(body, pending);
    stamps.set(body, Date.now());
  }

  return pending;
}

/** Forget cached palettes (after a theme change, so the next editor sees it). */
export function clearDesignPalettes(): void {
  cache.clear();
  draftCache.clear();
  stamps.clear();
}

/** WCAG 2.x relative luminance contrast of two hex colours (for previews of explicit text colours). */
export function relativeLuminance(hex: string): number {
  const h = hex.replace("#", "");
  const full = h.length === 3 ? h.split("").map((c) => c + c).join("") : h.slice(0, 6);
  const [r, g, bl] = [0, 2, 4].map((i) => parseInt(full.slice(i, i + 2), 16) / 255).map((c) =>
    c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4),
  );
  return 0.2126 * r + 0.7152 * g + 0.0722 * bl;
}

export function contrastRatioExact(a: string, b: string): number {
  const [l1, l2] = [relativeLuminance(a), relativeLuminance(b)].sort((x, y) => y - x);
  return (l1 + 0.05) / (l2 + 0.05);
}

export function contrastRatio(a: string, b: string): number {
  return Math.round(contrastRatioExact(a, b) * 100) / 100;
}
