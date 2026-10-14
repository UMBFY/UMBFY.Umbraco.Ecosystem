import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

/** Result of "Start from this style" (mirrors HeaderBuilderStartResult on the server). */
export interface HeaderBuilderStartResult {
  created: boolean;
  message: string;
  rows: string[];
}

/** Builds the Custom Header Layout of a Site Settings / Header node from its Header Style (saved as a draft). */
export function startHeaderFromStyle(
  getConfig: StarterKitAuthConfigProvider,
  documentKey: string,
  replace = false,
): Promise<HeaderBuilderStartResult> {
  return starterKitFetch<HeaderBuilderStartResult>(
    getConfig,
    `header-builder/${encodeURIComponent(documentKey)}/start-from-style${replace ? "?replace=true" : ""}`,
    { method: "POST" },
  );
}
