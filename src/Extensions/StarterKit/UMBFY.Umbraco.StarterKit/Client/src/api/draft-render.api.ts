import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";
import type { UmbBlockDataType } from "@umbraco-cms/backoffice/block";

export interface DraftBlockRenderRequest {
  contentTypeAlias: string;
  content?: UmbBlockDataType | null;
  settings?: UmbBlockDataType | null;
  siteScopeId?: string | null;
  blockKey?: string | null;
  themeCss?: string | null;
  revision?: number;
}

export interface DraftBlockRenderResult {
  html: string;
  documentHtml: string;
  contentTypeAlias: string;
  variantId: string;
  revision: number;
  themeStylesheetHref?: string | null;
  error?: string | null;
}

export function requestDraftBlockRender(
  getConfig: StarterKitAuthConfigProvider,
  body: DraftBlockRenderRequest,
  signal?: AbortSignal,
): Promise<DraftBlockRenderResult> {
  return starterKitFetch<DraftBlockRenderResult>(getConfig, "draft-render/block", {
    method: "POST",
    body: JSON.stringify(body),
    signal,
  });
}
