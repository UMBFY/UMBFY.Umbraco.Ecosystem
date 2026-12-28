import type { DesignScheme } from "./design.api.js";
import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";
import type { ThemeRecipe } from "../shared/theme-designer.js";

export interface ThemeDesignerPreset {
  id: string;
  name: string;
  description: string;
  recipe: ThemeRecipe;
  /**
   * ADR-0020: the preset as native theme property values, each in the form its editor takes (an array for a
   * dropdown), or null for a field another preset sets and this one leaves empty. The "Based on" picker asks before
   * it clears a value there. It writes the rest into the theme's own properties, so the properties stay the one
   * owner of the design.
   */
  values?: Record<string, string | string[] | null>;
}

export interface ThemeDesignerFont {
  id: string;
  name: string;
  source: "system" | "google" | "custom";
  category: "sans" | "serif" | "display" | "mono";
  stack: string;
}

export interface ThemeDesignerSite {
  name: string;
  ownsTheme: boolean;
  logoUrl?: string | null;
  pages: Array<{ name: string; url: string }>;
}

/** A ready colour combination for the Colours tab: the colour fields it fills, alias to stored value. */
export interface ThemeDesignerPalette {
  id: string;
  name: string;
  mood: string;
  values: Record<string, string>;
}

export interface ThemeDesignerOptions {
  presets: ThemeDesignerPreset[];
  palettes?: ThemeDesignerPalette[];
  fonts: ThemeDesignerFont[];
  lockablePanels: string[];
  canManageLocks: boolean;
  sites: ThemeDesignerSite[];
}

export interface ThemeDesignerContrast {
  id: string;
  label: string;
  foreground: string;
  background: string;
  ratio: number;
  required: number;
  passes: boolean;
  blocking: boolean;
  field?: string | null;
  suggestion?: string | null;
}

export interface ThemeDesignerPreview {
  token: string;
  queryKey: string;
  css: string;
  fontsHref?: string | null;
  contrast: ThemeDesignerContrast[];
  /** SK-08.12: the theme's colour schemes with their readability checks. */
  schemes?: DesignScheme[];
  /** 0.71: theme colours the header and footer text fields offer (token id, name, value in this theme). */
  colors?: ThemeColorChoice[];
  /** 0.71: what each optional brand colour field is when left on Auto (field → hex). */
  auto?: Record<string, string>;
}

export interface ThemeColorChoice {
  id: string;
  name: string;
  value: string;
}

export function fetchThemeDesignerOptions(
  getConfig: StarterKitAuthConfigProvider,
  themeKey: string | undefined,
  signal?: AbortSignal,
): Promise<ThemeDesignerOptions> {
  const query = themeKey ? `?themeKey=${encodeURIComponent(themeKey)}` : "";
  return starterKitFetch<ThemeDesignerOptions>(getConfig, `theme-designer/options${query}`, { signal });
}

/** The designs and palettes a theme's values can come from. */
export interface ThemeSources {
  presets: ThemeDesignerPreset[];
  palettes: ThemeDesignerPalette[];
}

let sources: Promise<ThemeSources> | undefined;

/** Loaded once for every colour field on the page: they ship with the package and do not change while it is open. */
export function loadThemeSources(getConfig: StarterKitAuthConfigProvider): Promise<ThemeSources> {
  sources ??= fetchThemeDesignerOptions(getConfig, undefined).then(
    (options) => ({ presets: options.presets ?? [], palettes: options.palettes ?? [] }),
    (error) => {
      sources = undefined;
      throw error;
    },
  );
  return sources;
}

/** The font catalogue on its own, for the native Font Picker fields (#434). */
export function fetchThemeFonts(
  getConfig: StarterKitAuthConfigProvider,
  signal?: AbortSignal,
): Promise<ThemeDesignerFont[]> {
  return starterKitFetch<ThemeDesignerFont[]>(getConfig, "theme-designer/fonts", { signal });
}

/** A font file picked in the Media library, as the server reads it (SK-08.3.1). */
export interface ThemeDesignerFontFile {
  url: string;
  format: "woff2" | "woff";
  suggestedName: string;
  weight: number;
  style: "normal" | "italic";
}

/** Resolves a Media item to a usable font file, or throws with the server's reason (.ttf, no file, …). */
export function fetchThemeFontFile(
  getConfig: StarterKitAuthConfigProvider,
  mediaKey: string,
  signal?: AbortSignal,
): Promise<ThemeDesignerFontFile> {
  return starterKitFetch<ThemeDesignerFontFile>(
    getConfig,
    `theme-designer/font-file?mediaKey=${encodeURIComponent(mediaKey)}`,
    { signal },
  );
}

export function requestThemePreview(
  getConfig: StarterKitAuthConfigProvider,
  recipe: ThemeRecipe,
  themeKey: string | undefined,
  token: string | undefined,
  signal?: AbortSignal,
): Promise<ThemeDesignerPreview> {
  return starterKitFetch<ThemeDesignerPreview>(getConfig, "theme-designer/preview", {
    method: "POST",
    body: JSON.stringify({ recipe, themeKey: themeKey ?? null, token: token ?? null }),
    signal,
  });
}
