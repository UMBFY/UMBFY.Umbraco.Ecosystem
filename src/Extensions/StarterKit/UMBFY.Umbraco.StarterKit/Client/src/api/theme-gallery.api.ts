import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

export interface ThemeGalleryTheme {
  key: string;
  name: string;
  published: boolean;
  hasDraft: boolean;
  isSiteTheme: boolean;
  colours: string[];
  basedOn?: string | null;
}

export interface ThemeGallery {
  folderKey: string;
  settingsKey?: string | null;
  themeDocumentTypeKey: string;
  themes: ThemeGalleryTheme[];
  canAssign: boolean;
}

export function fetchThemeGallery(
  getConfig: StarterKitAuthConfigProvider,
  folderKey: string,
  signal?: AbortSignal,
): Promise<ThemeGallery> {
  return starterKitFetch<ThemeGallery>(
    getConfig,
    `theme-designer/gallery?folderKey=${encodeURIComponent(folderKey)}`,
    { signal },
  );
}

export function assignSiteTheme(
  getConfig: StarterKitAuthConfigProvider,
  folderKey: string,
  themeKey: string,
  signal?: AbortSignal,
): Promise<void> {
  return starterKitFetch<void>(getConfig, "theme-designer/gallery/assign", {
    method: "POST",
    body: JSON.stringify({ folderKey, themeKey }),
    signal,
  });
}
