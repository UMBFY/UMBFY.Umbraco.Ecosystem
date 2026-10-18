/** Theme Designer model (mirrors ThemeRecipe on the server) and pure helpers. */

export interface RecipeColors {
  primary: string;
  secondary?: string | null;
  accent?: string | null;
  background: string;
  text?: string | null;
  /** Heading colour (optional; defaults to body text). */
  heading?: string | null;
  /** Hover shade of the main brand colour (optional; derived when unset). */
  primaryHover?: string | null;
  /** Hover colour of links (optional; derived when unset). */
  linkHover?: string | null;
  dark?: string | null;
}

export interface RecipeFontFile {
  url: string;
  weight: number;
  style: "normal" | "italic";
}

export interface RecipeFont {
  id: string;
  name?: string | null;
  category?: string | null;
  files?: RecipeFontFile[] | null;
}

/** SK-08.12: a custom colour scheme (background + optional text colour; the rest is derived). */
export interface RecipeScheme {
  id: string;
  name: string;
  background: string;
  foreground?: string | null;
}

/** SK-08.12: a button style defined by the theme. */
export interface RecipeButtonStyle {
  id: string;
  name: string;
  base: "solid" | "outline" | "ghost" | "link";
  scheme: string;
  shape?: "square" | "rounded" | "pill" | null;
  size?: "compact" | "normal" | "roomy" | null;
  case?: "normal" | "uppercase" | null;
  weight?: "regular" | "semibold" | "bold" | null;
}

/** SK-08.14: a heading or paragraph style defined by the theme. */
export interface RecipeTextStyle {
  id: string;
  name: string;
  roleId: string;
  group: "Display" | "Heading" | "Body" | "Small" | string;
  weight?: "regular" | "medium" | "semibold" | "bold" | null;
  scheme?: string | null;
  gradientFrom?: string | null;
  gradientTo?: string | null;
  gradientAngle?: number | null;
}

/** THEME-R07: a Section Style preset (background scheme/gradient plus optional spacing tokens). */
export interface RecipeSectionStyle {
  id: string;
  name: string;
  scheme?: string | null;
  gradientFrom?: string | null;
  gradientTo?: string | null;
  gradientAngle?: number | null;
  shadow?: "none" | "subtle" | "soft" | "elevated" | null;
  radius?: "none" | "small" | "medium" | "large" | null;
  padding?: "compact" | "normal" | "spacious" | null;
}

/** THEME-R06: Header appearance palette (layout stays in Header Designer). */
export interface RecipeHeaderAppearance {
  background?: string | null;
  navText?: string | null;
  navHover?: string | null;
  navActive?: string | null;
  dropdownBackground?: string | null;
  dropdownText?: string | null;
  dropdownHoverBackground?: string | null;
  stickyBackground?: string | null;
  stickyNavText?: string | null;
  logoVariant?: "light" | "dark" | null;
  ctaButtonStyleId?: string | null;
}

/** THEME-R06: Footer appearance palette (layout stays in Footer Designer). */
export interface RecipeFooterAppearance {
  background?: string | null;
  headingText?: string | null;
  bodyText?: string | null;
  link?: string | null;
  linkHover?: string | null;
  mutedText?: string | null;
  bottomBarBackground?: string | null;
  bottomBarText?: string | null;
  newsletterBackground?: string | null;
  newsletterButtonStyleId?: string | null;
}

export const MAX_CUSTOM_SCHEMES = 8;
/** Practical soft limit per style registry (mirrors server StyleRegistry.SoftMaxStyles). */
export const SOFT_STYLE_LIMIT = 48;
/** @deprecated Use SOFT_STYLE_LIMIT — kept for existing imports. */
export const MAX_BUTTON_STYLES = SOFT_STYLE_LIMIT;
/** @deprecated Use SOFT_STYLE_LIMIT — kept for existing imports. */
export const MAX_TEXT_STYLES = SOFT_STYLE_LIMIT;

export const CONTENT_DEFAULT_ID = "umbfy-content-default";
export const BUTTON_DEFAULT_ID = "umbfy-button-default";
export const SECTION_DEFAULT_ID = "umbfy-section-default";

const CONTENT_PREFIX = "umbfy-c";
const BUTTON_PREFIX = "umbfy-btn-";
const SECTION_PREFIX = "umbfy-s";

function parseSequentialStyleNumber(id: string, prefix: string): number | null {
  if (!id.startsWith(prefix)) return null;
  const n = Number.parseInt(id.slice(prefix.length), 10);
  return Number.isFinite(n) && n > 0 ? n : null;
}

function allocateStyleId(prefix: string, nextId: number, taken: string[]): { id: string; nextId: number } {
  let floor = Math.max(1, nextId);
  for (const id of taken) {
    const n = parseSequentialStyleNumber(id, prefix);
    if (n != null) floor = Math.max(floor, n + 1);
  }
  return { id: `${prefix}${floor}`, nextId: floor + 1 };
}

export function allocateContentStyleId(nextId: number, taken: string[]): { id: string; nextId: number } {
  return allocateStyleId(CONTENT_PREFIX, nextId, taken);
}

export function allocateButtonStyleId(nextId: number, taken: string[]): { id: string; nextId: number } {
  return allocateStyleId(BUTTON_PREFIX, nextId, taken);
}

export function allocateSectionStyleId(nextId: number, taken: string[]): { id: string; nextId: number } {
  return allocateStyleId(SECTION_PREFIX, nextId, taken);
}

export function ensureDefaultButtonStyles(
  buttons?: { styles?: RecipeButtonStyle[] | null; nextId?: number } | null,
): { styles: RecipeButtonStyle[]; nextId: number } {
  const styles = [...(buttons?.styles ?? [])];
  let next = Math.max(1, buttons?.nextId ?? 1);
  if (!styles.some((s) => s.id === BUTTON_DEFAULT_ID)) {
    styles.unshift({ id: BUTTON_DEFAULT_ID, name: "Default Button", base: "solid", scheme: "brand" });
  }
  for (const s of styles) {
    const n = parseSequentialStyleNumber(s.id, BUTTON_PREFIX);
    if (n != null) next = Math.max(next, n + 1);
  }
  return { styles, nextId: next };
}

export function ensureDefaultContentStyles(
  text?: { styles?: RecipeTextStyle[] | null; nextId?: number } | null,
): { styles: RecipeTextStyle[]; nextId: number } {
  const styles = [...(text?.styles ?? [])];
  let next = Math.max(1, text?.nextId ?? 1);
  if (!styles.some((s) => s.id === CONTENT_DEFAULT_ID)) {
    styles.unshift({ id: CONTENT_DEFAULT_ID, name: "Default Content", roleId: "type.body", group: "Body" });
  }
  for (const s of styles) {
    const n = parseSequentialStyleNumber(s.id, CONTENT_PREFIX);
    if (n != null) next = Math.max(next, n + 1);
  }
  return { styles, nextId: next };
}

export function ensureDefaultSectionStyles(
  sections?: { styles?: RecipeSectionStyle[] | null; nextId?: number } | null,
): { styles: RecipeSectionStyle[]; nextId: number } {
  const styles = [...(sections?.styles ?? [])];
  let next = Math.max(1, sections?.nextId ?? 1);
  if (!styles.some((s) => s.id === SECTION_DEFAULT_ID)) {
    styles.unshift({ id: SECTION_DEFAULT_ID, name: "Default Section", padding: "normal" });
  }
  for (const s of styles) {
    const n = parseSequentialStyleNumber(s.id, SECTION_PREFIX);
    if (n != null) next = Math.max(next, n + 1);
  }
  return { styles, nextId: next };
}
const BUILT_IN_SCHEMES = ["page", "surface", "soft", "muted", "light", "brand", "brand-secondary", "accent", "dark", "success", "warning", "error"];
const BUILT_IN_BUTTONS = ["primary", "secondary", "outline", "ghost", "text", "destructive"];
const BUILT_IN_TEXT = ["display-xl", "display-l", "display-m", "heading-xl", "heading-l", "heading-m", "heading-s", "body-l", "body-m", "body-s", "caption", "eyebrow"];

/** A safe, unique id from a name (lowercase, hyphens), never a built-in id. */
export function idFromName(name: string, taken: string[], builtIns: string[] = [...BUILT_IN_SCHEMES, ...BUILT_IN_BUTTONS, ...BUILT_IN_TEXT]): string {
  let base = name.toLowerCase().normalize("NFKD").replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "").slice(0, 28);
  if (!/^[a-z]/.test(base)) base = "c-" + base;
  if (base.length < 2) base = "custom";
  let id = base;
  for (let i = 2; taken.includes(id) || builtIns.includes(id); i++) id = `${base}-${i}`;
  return id;
}

export interface ThemeRecipe {
  schemaVersion?: number;
  basedOn?: string | null;
  colors: RecipeColors;
  /** SK-08.12: custom colour schemes. */
  palette?: { schemes?: RecipeScheme[] | null } | null;
  /** SK-08.12 / THEME-R04: Button Style registry. */
  buttons?: { styles?: RecipeButtonStyle[] | null; nextId?: number } | null;
  /** SK-08.14 / THEME-R03: Content Style registry. */
  text?: { styles?: RecipeTextStyle[] | null; nextId?: number } | null;
  /** THEME-R07: Section Style registry. */
  sections?: { styles?: RecipeSectionStyle[] | null; nextId?: number } | null;
  /** THEME-R06: Header appearance palette. */
  header?: RecipeHeaderAppearance | null;
  /** THEME-R06: Footer appearance palette. */
  footer?: RecipeFooterAppearance | null;
  fonts: { heading: RecipeFont; body: RecipeFont; hosting: "google" | "self" };
  type: {
    baseSize: number;
    scale: "compact" | "balanced" | "dramatic";
    headingWeight: number;
    uppercaseHeadings: boolean;
    lineHeight: "tight" | "normal" | "relaxed";
    /** Schema 2 (SK-08.4.1): null/undefined inherits. */
    headingLineHeight?: "tight" | "normal" | "relaxed" | null;
    headingTracking?: "tight" | "normal" | "wide" | null;
    bodyTracking?: "normal" | "wide" | null;
    paragraphSpacing?: "compact" | "normal" | "relaxed" | null;
    bodyWeight?: "light" | "regular" | "medium" | null;
  };
  shape: {
    corners: "sharp" | "subtle" | "soft" | "rounded" | "extra" | "pill";
    buttons: "square" | "rounded" | "pill";
    buttonCase: "normal" | "uppercase";
    shadows: "none" | "subtle" | "strong";
    /** Schema 2 (SK-08.4.1): per-element shapes and depth; null/undefined inherits. */
    cards?: ElementCorners | null;
    images?: ElementCorners | null;
    inputs?: "sharp" | "subtle" | "soft" | "rounded" | "pill" | null;
    dropdowns?: "sharp" | "subtle" | "soft" | "rounded" | "extra" | null;
    borderWidth?: "none" | "thin" | "medium" | "thick" | null;
    cardShadow?: ShadowPreset | null;
    dropdownShadow?: ShadowPreset | null;
    headerShadow?: ShadowPreset | null;
  };
  layout: {
    width: "narrow" | "standard" | "wide" | "fluid";
    density: "compact" | "balanced" | "airy";
    /** Schema 2 (SK-08.4.2): defaults for sections; null/undefined inherits. */
    sectionWidth?: "standard" | "wide" | "extra-wide" | "full" | null;
    headingAlign?: "start" | "center" | "end" | null;
  };
  /** Logo size and whether the site name sits beside the image. */
  logo?: {
    size?: "small" | "medium" | "large" | "xlarge" | null;
    /** Custom height in px (20–120); overrides size when set. */
    height?: number | null;
    /** Show site name beside the logo image (name always shows when there is no image). */
    showName?: boolean;
  } | null;
  /** Schema 2 (SK-08.4.1): spacing beyond density; null/undefined inherits. */
  spacing?: {
    unit?: "compact" | "standard" | "roomy" | null;
    section?: "compact" | "comfortable" | "spacious" | "extra" | null;
    mobile?: "same" | "reduced" | "compact" | null;
    gutter?: "tight" | "standard" | "roomy" | null;
    cardPadding?: "compact" | "comfortable" | "spacious" | null;
    gap?: "tight" | "standard" | "loose" | null;
    rhythm?: "tight" | "normal" | "relaxed" | null;
  } | null;
  /** Schema 2 (SK-08.4.1): transition speed and feel; null/undefined inherits. */
  motion?: {
    speed?: "instant" | "fast" | "normal" | "slow" | null;
    easing?: "standard" | "smooth" | "snappy" | "gentle" | null;
    hoverLift?: "none" | "subtle" | "normal" | "strong" | null;
  } | null;
  /**
   * SK-NEXT-02: named responsive breakpoint scale; null/undefined inherits design-system defaults
   * (tablet 40rem / desktop 64rem / wide 80rem).
   */
  breakpoints?: {
    preset?: "compact" | "standard" | "wide" | null;
  } | null;
  darkMode: "off" | "auto";
  overrides?: Record<string, string> | null;
  /** Phase D: author CSS appended after compiled theme CSS. */
  customCss?: string | null;
  /** Phase D: author JS stored with the theme (site must allow theme scripts). */
  customJs?: string | null;
  locks?: string[] | null;
}

export type ElementCorners = "sharp" | "subtle" | "soft" | "rounded" | "extra" | "pill" | "leaf";
export type ShadowPreset = "none" | "subtle" | "soft" | "elevated" | "floating" | "strong";

export type Panel = "colors" | "fonts" | "type" | "shape" | "layout" | "motion" | "advanced";

export type Spacing = NonNullable<ThemeRecipe["spacing"]>;
export type Motion = NonNullable<ThemeRecipe["motion"]>;
export type Breakpoints = NonNullable<ThemeRecipe["breakpoints"]>;
export type Logo = NonNullable<ThemeRecipe["logo"]>;

/** Named breakpoint scales shown in Theme Designer 2.0 (mirrors ThemeRecipeBuilder). */
export const BREAKPOINT_PRESETS: ReadonlyArray<{
  id: NonNullable<Breakpoints["preset"]>;
  name: string;
  help: string;
  tablet: string;
  desktop: string;
  wide: string;
}> = [
  { id: "compact", name: "Compact", help: "Layouts switch earlier — good for content-heavy sites.", tablet: "36rem", desktop: "56rem", wide: "72rem" },
  { id: "standard", name: "Standard", help: "Design-system defaults used by the site stylesheet.", tablet: "40rem", desktop: "64rem", wide: "80rem" },
  { id: "wide", name: "Wide", help: "Layouts switch later — keeps columns longer on mid-size screens.", tablet: "48rem", desktop: "72rem", wide: "90rem" },
];

export const LOGO_SIZES: ReadonlyArray<{ id: NonNullable<Logo["size"]>; name: string; rem: string }> = [
  { id: "small", name: "Small", rem: "2rem" },
  { id: "medium", name: "Medium", rem: "2.5rem" },
  { id: "large", name: "Large", rem: "3.25rem" },
  { id: "xlarge", name: "Extra large", rem: "4.5rem" },
];

export const DEFAULT_RECIPE: ThemeRecipe = {
  schemaVersion: 2,
  colors: { primary: "#2563EB", background: "white" },
  fonts: { heading: { id: "system:sans" }, body: { id: "system:sans" }, hosting: "google" },
  type: { baseSize: 16, scale: "balanced", headingWeight: 700, uppercaseHeadings: false, lineHeight: "normal" },
  shape: { corners: "soft", buttons: "rounded", buttonCase: "normal", shadows: "subtle" },
  layout: { width: "standard", density: "balanced" },
  darkMode: "off",
};

/** Merges a stored value (object or JSON string) over the defaults, section by section. */
export function toRecipe(raw: unknown): ThemeRecipe {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = raw.trim() ? JSON.parse(raw) : null;
    } catch {
      value = null;
    }
  }

  const v = (value && typeof value === "object" && !Array.isArray(value) ? value : {}) as Partial<ThemeRecipe>;
  return {
    ...DEFAULT_RECIPE,
    ...v,
    colors: { ...DEFAULT_RECIPE.colors, ...(v.colors ?? {}) },
    fonts: {
      ...DEFAULT_RECIPE.fonts,
      ...(v.fonts ?? {}),
      heading: { ...DEFAULT_RECIPE.fonts.heading, ...(v.fonts?.heading ?? {}) },
      body: { ...DEFAULT_RECIPE.fonts.body, ...(v.fonts?.body ?? {}) },
    },
    type: { ...DEFAULT_RECIPE.type, ...(v.type ?? {}) },
    shape: { ...DEFAULT_RECIPE.shape, ...(v.shape ?? {}) },
    layout: { ...DEFAULT_RECIPE.layout, ...(v.layout ?? {}) },
    buttons: v.buttons
      ? { styles: v.buttons.styles ?? null, ...(v.buttons.nextId != null ? { nextId: v.buttons.nextId } : {}) }
      : undefined,
    text: v.text
      ? { styles: v.text.styles ?? null, ...(v.text.nextId != null ? { nextId: v.text.nextId } : {}) }
      : undefined,
    sections: v.sections
      ? { styles: v.sections.styles ?? null, ...(v.sections.nextId != null ? { nextId: v.sections.nextId } : {}) }
      : undefined,
    header: v.header ?? undefined,
    footer: v.footer ?? undefined,
  };
}

/** Applies a preset but keeps the theme's locks (they are not part of a look). */
export function applyPreset(current: ThemeRecipe, preset: ThemeRecipe, presetId: string): ThemeRecipe {
  return { ...toRecipe(preset), basedOn: presetId, locks: current.locks ?? null, overrides: null };
}

export function isLocked(recipe: ThemeRecipe, panel: Panel, canManageLocks: boolean): boolean {
  return !canManageLocks && (recipe.locks ?? []).includes(panel);
}

export function normalizeHex(value: string | null | undefined): string | null {
  if (!value) return null;
  let hex = value.trim().replace(/^#/, "");
  if (/^[0-9a-f]{3}$/i.test(hex)) hex = hex.split("").map((c) => c + c).join("");
  if (/^[0-9a-f]{8}$/i.test(hex)) hex = hex.slice(0, 6);
  return /^[0-9a-f]{6}$/i.test(hex) ? `#${hex.toUpperCase()}` : null;
}

/**
 * Adds (or replaces) the preview token on a page URL.
 * Always rewrites to the backoffice origin so AbsoluteUrls that point at a
 * configured site domain (different host) still load inside the designer iframe.
 */
export function previewUrl(pageUrl: string, queryKey: string, token: string): string {
  const url = new URL(pageUrl, window.location.origin);
  const here = new URL(window.location.origin);
  url.protocol = here.protocol;
  url.host = here.host;
  url.searchParams.set(queryKey, token);
  return url.toString();
}

/** First-run Essentials checklist items (dismissed separately in the UI). */
export type EssentialsCheckItem = { id: string; label: string; done: boolean };

/** Progress for the Theme Designer first-run checklist. */
export function essentialsChecklist(recipe: ThemeRecipe): EssentialsCheckItem[] {
  const def = DEFAULT_RECIPE;
  const started = Boolean(recipe.basedOn);
  return [
    { id: "preset", label: "Starting look chosen", done: started },
    {
      id: "colour",
      label: "Brand colour set",
      done: started || recipe.colors.primary !== def.colors.primary,
    },
    {
      id: "fonts",
      label: "Fonts chosen",
      done:
        started
        || recipe.fonts.heading.id !== def.fonts.heading.id
        || recipe.fonts.body.id !== def.fonts.body.id,
    },
    {
      id: "preview",
      label: "Preview looks right on Home",
      done: started || recipe.colors.primary !== def.colors.primary,
    },
  ];
}

/**
 * Dominant brand colours of an image (RGBA pixel data): ignores transparent, near-white, near-black
 * and grey pixels, groups similar colours and returns the most common ones, most frequent first.
 */
export function extractPalette(data: ArrayLike<number>, max = 5): string[] {
  const buckets = new Map<string, { count: number; r: number; g: number; b: number }>();
  for (let i = 0; i + 3 < data.length; i += 4) {
    const r = data[i];
    const g = data[i + 1];
    const b = data[i + 2];
    const a = data[i + 3];
    if (a < 128) continue;
    const maxC = Math.max(r, g, b);
    const minC = Math.min(r, g, b);
    if (maxC > 240 && minC > 240) continue; // white
    if (maxC < 20) continue; // black
    if (maxC - minC < 28) continue; // grey
    const key = `${r >> 5}-${g >> 5}-${b >> 5}`;
    const bucket = buckets.get(key) ?? { count: 0, r: 0, g: 0, b: 0 };
    bucket.count++;
    bucket.r += r;
    bucket.g += g;
    bucket.b += b;
    buckets.set(key, bucket);
  }

  const hex = (n: number) => Math.round(n).toString(16).padStart(2, "0").toUpperCase();
  return [...buckets.values()]
    .sort((x, y) => y.count - x.count)
    .slice(0, max)
    .map((c) => `#${hex(c.r / c.count)}${hex(c.g / c.count)}${hex(c.b / c.count)}`);
}

/** Popular, proven heading + body combinations. */
export const FONT_PAIRINGS: ReadonlyArray<{ name: string; heading: string; body: string }> = [
  { name: "Modern", heading: "google:inter", body: "google:inter" },
  { name: "Editorial", heading: "google:playfair-display", body: "google:source-sans-3" },
  { name: "Tech", heading: "google:space-grotesk", body: "google:inter" },
  { name: "Elegant", heading: "google:fraunces", body: "google:dm-sans" },
  { name: "Friendly", heading: "google:nunito", body: "google:nunito" },
  { name: "Corporate", heading: "google:montserrat", body: "google:open-sans" },
  { name: "Classic", heading: "google:lora", body: "google:lato" },
  { name: "Fast (no download)", heading: "system:sans", body: "system:sans" },
];

// ------------------------------------------------------------------ schema 2 editing (SK-08.4.2)

type OptionalKey<T> = { [K in keyof T]-?: undefined extends T[K] ? K : null extends T[K] ? K : never }[keyof T];

/** Sets an optional (inheritable) choice; null resets it to the inherited value. */
export function setOptional<S extends "type" | "shape" | "layout", K extends OptionalKey<ThemeRecipe[S]>>(
  recipe: ThemeRecipe,
  section: S,
  key: K,
  value: ThemeRecipe[S][K] | null,
): ThemeRecipe {
  const next = { ...recipe[section] } as Record<string, unknown>;
  if (value == null) delete next[key as string];
  else next[key as string] = value;
  return { ...recipe, [section]: next };
}

/** Sets a spacing choice; an empty spacing section is removed (inherits everything). */
export function setSpacing<K extends keyof Spacing>(recipe: ThemeRecipe, key: K, value: Spacing[K] | null): ThemeRecipe {
  return { ...recipe, spacing: compact({ ...(recipe.spacing ?? {}), [key]: value }) };
}

/** Sets a motion choice; an empty motion section is removed (inherits everything). */
export function setMotion<K extends keyof Motion>(recipe: ThemeRecipe, key: K, value: Motion[K] | null): ThemeRecipe {
  return { ...recipe, motion: compact({ ...(recipe.motion ?? {}), [key]: value }) };
}

/** Sets the breakpoint preset; null clears the section (inherits design-system defaults). */
export function setBreakpoints(recipe: ThemeRecipe, preset: Breakpoints["preset"] | null): ThemeRecipe {
  return { ...recipe, breakpoints: preset ? { preset } : null };
}

/** Sets a logo choice; an empty logo section is removed (inherits everything). */
export function setLogo(recipe: ThemeRecipe, patch: Partial<Logo>): ThemeRecipe {
  const next = { ...(recipe.logo ?? {}), ...patch } as Logo;
  if (patch.height != null) delete (next as { size?: unknown }).size;
  if (patch.size != null) delete (next as { height?: unknown }).height;
  const cleaned: Logo = {};
  if (next.size) cleaned.size = next.size;
  if (typeof next.height === "number") cleaned.height = Math.min(120, Math.max(20, Math.round(next.height)));
  if (next.showName) cleaned.showName = true;
  return { ...recipe, logo: Object.keys(cleaned).length ? cleaned : null };
}

function compact<T extends object>(value: T): T | null {
  const entries = Object.entries(value).filter(([, v]) => v != null);
  return entries.length ? (Object.fromEntries(entries) as T) : null;
}

/** Motion intensity presets: one click sets speed, feel and hover together. */
export const MOTION_INTENSITIES: ReadonlyArray<{ id: string; name: string; help: string; motion: Required<{ [K in keyof Motion]: NonNullable<Motion[K]> }> }> = [
  { id: "none", name: "None", help: "Changes happen instantly.", motion: { speed: "instant", easing: "standard", hoverLift: "none" } },
  { id: "calm", name: "Calm", help: "Slow, gentle transitions.", motion: { speed: "slow", easing: "gentle", hoverLift: "subtle" } },
  { id: "balanced", name: "Balanced", help: "Smooth and unobtrusive.", motion: { speed: "normal", easing: "smooth", hoverLift: "normal" } },
  { id: "lively", name: "Lively", help: "Quick and snappy.", motion: { speed: "fast", easing: "snappy", hoverLift: "strong" } },
];

/** The intensity preset the motion choices match, if any. */
export function motionIntensity(recipe: ThemeRecipe): string | null {
  const m = recipe.motion ?? {};
  return MOTION_INTENSITIES.find((p) => p.motion.speed === m.speed && p.motion.easing === m.easing && p.motion.hoverLift === m.hoverLift)?.id ?? null;
}

/** Panels whose inheritable choices can be reset in one go. */
export type ResettableSection = "type" | "spacing" | "shape" | "layout" | "motion" | "breakpoints";

const OPTIONAL_FIELDS: Record<"type" | "shape" | "layout", string[]> = {
  type: ["headingLineHeight", "headingTracking", "bodyTracking", "paragraphSpacing", "bodyWeight"],
  shape: ["cards", "images", "inputs", "dropdowns", "borderWidth", "cardShadow", "dropdownShadow", "headerShadow"],
  layout: ["sectionWidth", "headingAlign"],
};

/** Resets every inheritable choice of a section (the original choices stay). */
export function resetSection(recipe: ThemeRecipe, section: ResettableSection): ThemeRecipe {
  if (section === "spacing") return { ...recipe, spacing: null };
  if (section === "motion") return { ...recipe, motion: null };
  if (section === "breakpoints") return { ...recipe, breakpoints: null };
  if (section === "layout") return { ...recipe, layout: resetOptional(recipe.layout, OPTIONAL_FIELDS.layout), logo: null };
  const next = { ...recipe[section] } as Record<string, unknown>;
  for (const key of OPTIONAL_FIELDS[section]) delete next[key];
  return { ...recipe, [section]: next };
}

function resetOptional<T extends object>(section: T, keys: string[]): T {
  const next = { ...section } as Record<string, unknown>;
  for (const key of keys) delete next[key];
  return next as T;
}

/** True when a section has inheritable choices set (shows "Reset to defaults"). */
export function hasOverrides(recipe: ThemeRecipe, section: ResettableSection): boolean {
  if (section === "spacing") return Object.values(recipe.spacing ?? {}).some((v) => v != null);
  if (section === "motion") return Object.values(recipe.motion ?? {}).some((v) => v != null);
  if (section === "breakpoints") return recipe.breakpoints?.preset != null;
  if (section === "layout") {
    const values = recipe.layout as Record<string, unknown>;
    return OPTIONAL_FIELDS.layout.some((key) => values[key] != null) || !!recipe.logo;
  }
  const values = recipe[section] as Record<string, unknown>;
  return OPTIONAL_FIELDS[section].some((key) => values[key] != null);
}

/** CSS radius used by the tiles (visual only, mirrors the server's element radii). */
export const CORNER_PREVIEW: Record<string, string> = {
  sharp: "0",
  subtle: "3px",
  soft: "6px",
  rounded: "12px",
  extra: "18px",
  pill: "999px",
  leaf: "14px 0",
};

/** CSS shadow used by the tiles (visual only). */
export const SHADOW_PREVIEW: Record<string, string> = {
  none: "none",
  subtle: "0 1px 3px rgba(0,0,0,.12)",
  soft: "0 4px 10px rgba(0,0,0,.12)",
  elevated: "0 8px 18px rgba(0,0,0,.16)",
  floating: "0 14px 28px rgba(0,0,0,.2)",
  strong: "0 16px 32px rgba(0,0,0,.32)",
};

/** Transition settings used by the motion demo (mirrors the server's motion tokens). */
export function motionPreview(recipe: ThemeRecipe): { duration: string; easing: string; lift: string } {
  const m = recipe.motion ?? {};
  const duration = { instant: "0ms", fast: "180ms", normal: "250ms", slow: "380ms" }[m.speed ?? "normal"] ?? "250ms";
  const easing = {
    standard: "ease",
    smooth: "cubic-bezier(0.4, 0, 0.2, 1)",
    snappy: "cubic-bezier(0.2, 0.8, 0.2, 1)",
    gentle: "cubic-bezier(0.25, 0.1, 0.25, 1)",
  }[m.easing ?? "standard"] ?? "ease";
  const lift = { none: "0", subtle: "-1px", normal: "-2px", strong: "-4px" }[m.hoverLift ?? "normal"] ?? "-2px";
  return { duration, easing, lift };
}

/** Designer sections (SK-NEXT-02 Theme Designer 2.0 left-nav). */
export type DesignerSection =
  | "start"
  | Panel
  | "spacing"
  | "backgrounds"
  | "breakpoints"
  | "locks"
  | "sections"
  | "headerChrome"
  | "footerChrome";

const cap = (v: string) => v[0].toUpperCase() + v.slice(1).replace("-", " ");
const BACKGROUNDS: Record<string, string> = { white: "White", warm: "Warm", cool: "Cool", tinted: "Tinted" };

/**
 * One-line summary of a section's current values, shown on its collapsed accordion row so editors
 * can scan the whole theme without opening every section.
 */
export function sectionSummary(
  recipe: ThemeRecipe,
  section: DesignerSection,
  fontName: (id: string) => string = (id) => id,
  presetName?: string,
): string {
  switch (section) {
    case "start":
      return presetName ? `Based on ${presetName}` : "Pick a starting look";
    case "colors":
      return `${recipe.colors.primary.toUpperCase()}${recipe.darkMode === "auto" ? " · dark mode" : ""}`;
    case "backgrounds":
      return `${BACKGROUNDS[recipe.colors.background] ?? "Custom"} page${recipe.colors.dark ? " · custom dark" : ""}`;
    case "breakpoints": {
      const preset = recipe.breakpoints?.preset;
      if (!preset) return "Default (40 / 64 / 80 rem)";
      const named = BREAKPOINT_PRESETS.find((p) => p.id === preset);
      return named ? `${named.name} · ${named.tablet} / ${named.desktop} / ${named.wide}` : "Default";
    }
    case "fonts": {
      const heading = recipe.fonts.heading.id === "custom" ? recipe.fonts.heading.name ?? "Custom" : fontName(recipe.fonts.heading.id);
      const body = recipe.fonts.body.id === "custom" ? recipe.fonts.body.name ?? "Custom" : fontName(recipe.fonts.body.id);
      return heading === body ? heading : `${heading} / ${body}`;
    }
    case "type":
      return `${recipe.type.baseSize}px · ${cap(recipe.type.scale)} headings${recipe.type.uppercaseHeadings ? " · capitals" : ""}`;
    case "spacing":
      return `${cap(recipe.layout.density)} whitespace${recipe.spacing?.section ? ` · ${cap(recipe.spacing.section)} sections` : ""}`;
    case "shape":
      return `${cap(recipe.shape.corners)} corners · ${cap(recipe.shape.buttons)} buttons · ${cap(recipe.shape.shadows)} shadows`;
    case "layout": {
      const logo = recipe.logo?.height
        ? `${recipe.logo.height}px logo`
        : recipe.logo?.size
          ? `${cap(recipe.logo.size)} logo`
          : null;
      return [
        `${recipe.layout.width === "fluid" ? "Full" : cap(recipe.layout.width)} width`,
        recipe.layout.headingAlign === "center"
          ? "centred headings"
          : recipe.layout.headingAlign === "end"
            ? "right headings"
            : null,
        logo,
        recipe.logo?.showName ? "name with logo" : null,
      ].filter(Boolean).join(" · ");
    }
    case "motion": {
      const id = motionIntensity(recipe);
      if (id) return MOTION_INTENSITIES.find((p) => p.id === id)!.name;
      return Object.values(recipe.motion ?? {}).some((v) => v != null) ? "Custom" : "Default";
    }
    case "advanced": {
      const n = Object.keys(recipe.overrides ?? {}).length;
      const font = recipe.fonts.heading.id === "custom" ? "Own font" : null;
      return [font, n ? `${n} token${n > 1 ? "s" : ""}` : null].filter(Boolean).join(" · ") || "Own font, tokens, copy & import";
    }
    case "locks": {
      const n = recipe.locks?.length ?? 0;
      return n ? `${n} locked` : "Nothing locked";
    }
    case "sections": {
      const n = ensureDefaultSectionStyles(recipe.sections).styles.filter((s) => s.id !== SECTION_DEFAULT_ID).length;
      return n ? `${n} custom style${n === 1 ? "" : "s"}` : "Default section style";
    }
    case "headerChrome":
      return recipe.header ? "Custom header palette" : "Default";
    case "footerChrome":
      return recipe.footer ? "Custom footer palette" : "Default";
  }
}
