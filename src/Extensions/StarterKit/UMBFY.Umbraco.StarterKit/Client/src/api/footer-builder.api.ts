import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

/** Result of "Start from this style" (mirrors FooterBuilderStartResult on the server). */
export interface FooterBuilderStartResult {
  created: boolean;
  message: string;
  rows: string[];
}

/** Builds the Custom Footer Layout of a Site Settings / Footer node from its Footer Style (saved as a draft). */
export function startFooterFromStyle(
  getConfig: StarterKitAuthConfigProvider,
  documentKey: string,
  replace = false,
): Promise<FooterBuilderStartResult> {
  return starterKitFetch<FooterBuilderStartResult>(
    getConfig,
    `footer-builder/${encodeURIComponent(documentKey)}/start-from-style${replace ? "?replace=true" : ""}`,
    { method: "POST" },
  );
}
