import type { ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import type { ContentStudioStudioContext, StudioSnapshot } from "../../context/content-studio-studio.context.js";

export const STUDIO_PAGE_SIZE = 25;
export const STUDIO_HEALTH_SIDELOAD_TAKE = 100;

export function documentEditorHref(contentKey: string): string {
  return `/umbraco/section/content/workspace/document/edit/${encodeURIComponent(contentKey)}`;
}

export function documentHealthHref(contentKey: string): string {
  return `${documentEditorHref(contentKey)}/invariant/view/content-studio-health`;
}

export function documentAiStudioHref(contentKey: string): string {
  return `${documentEditorHref(contentKey)}/invariant/view/content-studio-ai-studio`;
}

export async function studioAuthConfig(
  getContext: (token: unknown) => Promise<unknown>,
  authToken: unknown,
): Promise<ContentStudioAuthConfig> {
  const auth = (await getContext(authToken)) as
    | { getOpenApiConfiguration?: () => { base?: string; credentials?: RequestCredentials; token: () => Promise<string | undefined> } }
    | undefined;
  const openApi = auth?.getOpenApiConfiguration?.();
  return {
    base: openApi?.base ?? "",
    token: openApi?.token ?? (async () => undefined),
    credentials: openApi?.credentials ?? "include",
  };
}

export type StudioScopeKey = string;

/** Stable key for site/culture/generation — used to abandon stale destination loads. */
export function studioScopeKey(snapshot: StudioSnapshot | undefined): StudioScopeKey {
  if (!snapshot) return "";
  return `${snapshot.generation}|${snapshot.selectedSiteRootKey ?? ""}|${snapshot.selectedCulture ?? ""}`;
}

export function observeStudioSnapshot(
  host: {
    consumeContext: (
      token: unknown,
      callback: (ctx: ContentStudioStudioContext | undefined) => void,
    ) => void;
    observe: (source: unknown, callback: (value: StudioSnapshot) => void) => void;
  },
  token: unknown,
  onSnapshot: (studio: ContentStudioStudioContext, snapshot: StudioSnapshot) => void,
): void {
  host.consumeContext(token, (ctx) => {
    if (!ctx) return;
    host.observe(ctx.snapshot, (snapshot) => onSnapshot(ctx, snapshot));
  });
}
