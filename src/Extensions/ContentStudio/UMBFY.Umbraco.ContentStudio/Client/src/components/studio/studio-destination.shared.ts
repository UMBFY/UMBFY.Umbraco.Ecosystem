import type { ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import type { ContentStudioStudioContext, StudioSnapshot } from "../../context/content-studio-studio.context.js";

export const STUDIO_PAGE_SIZE = 25;

export type DocumentWorkspaceViewAlias = "content-studio-health" | "content-studio-ai-studio";

export type DocumentWorkspaceVariant =
  | { kind: "invariant" }
  | { kind: "culture"; culture: string }
  | { kind: "unauthorized"; requested: string; available: string[] };

export type DocumentWorkspaceLinkInput = {
  contentKey: string;
  /** Cultures present on the document. Empty ⇒ invariant document. */
  availableCultures?: readonly string[] | null;
  /** Studio-selected culture the editor is authorized to use. */
  selectedCulture?: string | null;
};

/** How Studio resolved culture selection for scoping / document routing. */
export type CultureSelectionState = "resolved" | "invariant" | "unresolved";

export function resolveCultureSelectionState(input: {
  culturesFailed?: boolean;
  cultures?: readonly unknown[] | null;
  selectedCulture?: string | null;
}): CultureSelectionState {
  if (input.culturesFailed) return "unresolved";
  if ((input.cultures?.length ?? 0) === 0) return "invariant";
  if (input.selectedCulture?.trim()) return "resolved";
  return "unresolved";
}

/**
 * Resolve the Umbraco workspace variant segment for a document link.
 * Invariant documents use `invariant`; culture-variant documents use an authorized culture.
 * Unresolved culture selection fails closed (no silent first-culture fallback).
 */
export function resolveDocumentWorkspaceVariant(
  input: DocumentWorkspaceLinkInput & { cultureSelection?: CultureSelectionState },
): DocumentWorkspaceVariant {
  const available = (input.availableCultures ?? [])
    .map((c) => c.trim())
    .filter((c) => c.length > 0 && c.toLowerCase() !== "invariant");

  if (available.length === 0) {
    return { kind: "invariant" };
  }

  if (input.cultureSelection === "unresolved") {
    return {
      kind: "unauthorized",
      requested: input.selectedCulture?.trim() || "",
      available: [...available],
    };
  }

  const requested = input.selectedCulture?.trim();
  if (!requested) {
    // Explicit invariant workspace with a culture-variant document — do not invent a culture.
    return { kind: "unauthorized", requested: "", available: [...available] };
  }

  const match = available.find((c) => c.toLowerCase() === requested.toLowerCase());
  if (match) {
    return { kind: "culture", culture: match };
  }

  return { kind: "unauthorized", requested, available: [...available] };
}

export function documentEditorHref(contentKey: string, variant?: DocumentWorkspaceVariant): string {
  const base = `/umbraco/section/content/workspace/document/edit/${encodeURIComponent(contentKey)}`;
  if (!variant || variant.kind === "unauthorized") return base;
  const segment = variant.kind === "invariant" ? "invariant" : encodeURIComponent(variant.culture);
  return `${base}/${segment}`;
}

export function documentWorkspaceViewHref(
  contentKey: string,
  viewAlias: DocumentWorkspaceViewAlias,
  variant: Exclude<DocumentWorkspaceVariant, { kind: "unauthorized" }>,
): string {
  return `${documentEditorHref(contentKey, variant)}/view/${viewAlias}`;
}

export function documentHealthHref(
  contentKey: string,
  availableCultures?: readonly string[] | null,
  selectedCulture?: string | null,
  cultureSelection?: CultureSelectionState,
): string | undefined {
  const variant = resolveDocumentWorkspaceVariant({
    contentKey,
    availableCultures,
    selectedCulture,
    cultureSelection,
  });
  if (variant.kind === "unauthorized") return undefined;
  return documentWorkspaceViewHref(contentKey, "content-studio-health", variant);
}

export function documentAiStudioHref(
  contentKey: string,
  availableCultures?: readonly string[] | null,
  selectedCulture?: string | null,
  cultureSelection?: CultureSelectionState,
): string | undefined {
  const variant = resolveDocumentWorkspaceVariant({
    contentKey,
    availableCultures,
    selectedCulture,
    cultureSelection,
  });
  if (variant.kind === "unauthorized") return undefined;
  return documentWorkspaceViewHref(contentKey, "content-studio-ai-studio", variant);
}

/**
 * Own a destination's in-flight requests: abort prior work and ignore out-of-order completions.
 * Combines with the shared Studio generation AbortSignal when provided.
 */
export class DestinationRequestGate {
  #seq = 0;
  #abort?: AbortController;

  begin(scopeSignal?: AbortSignal): {
    seq: number;
    signal: AbortSignal;
    isCurrent: () => boolean;
  } {
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    const seq = ++this.#seq;

    if (scopeSignal) {
      if (scopeSignal.aborted) {
        abort.abort();
      } else {
        const onAbort = () => abort.abort();
        scopeSignal.addEventListener("abort", onAbort, { once: true });
        abort.signal.addEventListener(
          "abort",
          () => scopeSignal.removeEventListener("abort", onAbort),
          { once: true },
        );
      }
    }

    return {
      seq,
      signal: abort.signal,
      isCurrent: () => this.#seq === seq && !abort.signal.aborted,
    };
  }

  get currentSeq(): number {
    return this.#seq;
  }

  abort(): void {
    this.#abort?.abort();
  }
}

/**
 * Studio culture filter for knowledge.
 * - unscoped: legacy BI (no culture gate)
 * - unresolved: fail closed (empty)
 * - invariant: empty-culture rows only
 * - culture: that culture plus empty-culture shared rows
 */
export type StudioCultureFilter =
  | { kind: "unscoped" }
  | { kind: "unresolved" }
  | { kind: "invariant" }
  | { kind: "culture"; culture: string };

export function studioCultureFilterFromSelection(
  state: CultureSelectionState,
  selectedCulture?: string | null,
): StudioCultureFilter {
  if (state === "unresolved") return { kind: "unresolved" };
  if (state === "invariant") return { kind: "invariant" };
  const culture = selectedCulture?.trim();
  if (!culture) return { kind: "unresolved" };
  return { kind: "culture", culture };
}

/**
 * Maps Studio culture selection to list API cultureScoped query params
 * (empty culture omitted; cultureScoped alone ⇒ invariant/blank-only).
 */
export function studioCultureListQuery(
  filter: StudioCultureFilter,
): { culture?: string; cultureScoped?: boolean } {
  if (filter.kind === "invariant") return { cultureScoped: true };
  if (filter.kind === "culture") return { culture: filter.culture, cultureScoped: true };
  // unscoped: omit; unresolved callers should not fetch.
  return {};
}

function cultureMatchesStudioFilter(
  sourceCulture: string | null | undefined,
  filter: StudioCultureFilter,
): boolean {
  if (filter.kind === "unscoped") return true;
  if (filter.kind === "unresolved") return false;
  const normalized = (sourceCulture ?? "").trim();
  if (filter.kind === "invariant") return !normalized;
  // Empty culture ⇒ shared across cultures within the source's website/profile scope.
  if (!normalized) return true;
  return normalized.toLowerCase() === filter.culture.toLowerCase();
}

/**
 * Knowledge sources visible for the selected Studio website/culture.
 * Includes website-specific rows for the selected site and profile-shared rows (no siteRootKey).
 * Never leaks another website's sources when one business profile is assigned to multiple sites.
 */
export function filterKnowledgeSourcesForStudioScope(
  sources: readonly KnowledgeSourceView[],
  siteRootKey: string,
  culture?: string | null,
  cultureFilter?: StudioCultureFilter,
): KnowledgeSourceView[] {
  const site = siteRootKey.trim();
  if (!site) return [];
  const filter =
    cultureFilter ??
    (culture == null || culture === undefined
      ? ({ kind: "unscoped" } as const)
      : culture.trim()
        ? ({ kind: "culture", culture: culture.trim() } as const)
        : ({ kind: "invariant" } as const));
  if (filter.kind === "unresolved") return [];

  return sources.filter((source) => {
    const sourceSite = (source.siteRootKey ?? "").trim();
    if (!sourceSite) {
      // Profile-shared knowledge (no website) — visible under any assigned site, still culture-gated.
      return cultureMatchesStudioFilter(source.culture, filter);
    }
    if (sourceSite !== site) return false;
    return cultureMatchesStudioFilter(source.culture, filter);
  });
}

/** True when the source is bound to a website but not a specific culture. */
export function isWebsiteSharedKnowledgeSource(source: KnowledgeSourceView): boolean {
  return !!(source.siteRootKey ?? "").trim() && !(source.culture ?? "").trim();
}

/** True when the source is profile-level (not bound to a website). */
export function isSharedProfileKnowledgeSource(source: KnowledgeSourceView): boolean {
  return !(source.siteRootKey ?? "").trim();
}

/** Inventory items visible for the selected Studio website/culture (client-side helper / tests). */
export function filterKnowledgeInventoryForStudioScope<
  T extends { siteRootKey?: string | null; culture?: string | null; sourceId?: string | null },
>(
  items: readonly T[],
  siteRootKey: string,
  culture: string | null | undefined,
  allowedSourceIds?: ReadonlySet<string>,
  cultureFilter?: StudioCultureFilter,
): T[] {
  const site = siteRootKey.trim();
  if (!site) return [];
  const filter =
    cultureFilter ??
    (culture == null || culture === undefined
      ? ({ kind: "unscoped" } as const)
      : culture.trim()
        ? ({ kind: "culture", culture: culture.trim() } as const)
        : ({ kind: "invariant" } as const));
  if (filter.kind === "unresolved") return [];

  return items.filter((item) => {
    if (allowedSourceIds && item.sourceId) {
      if (!allowedSourceIds.has(item.sourceId)) return false;
    }
    const itemSite = (item.siteRootKey ?? "").trim();
    if (itemSite && itemSite !== site) return false;
    return cultureMatchesStudioFilter(item.culture, filter);
  });
}

/**
 * Apply knowledge load results only when the request is still current.
 * Accepts sources completed before or after inventory (race-safe).
 */
export function commitKnowledgeLoadResults<TSources, TInventory>(input: {
  isCurrent: () => boolean;
  sources: TSources;
  inventory: TInventory;
  apply: (sources: TSources, inventory: TInventory) => void;
}): boolean {
  if (!input.isCurrent()) return false;
  input.apply(input.sources, input.inventory);
  return input.isCurrent();
}

export async function studioAuthConfig(
  getContext: (token: unknown) => Promise<unknown>,
  authToken: unknown,
): Promise<ContentStudioAuthConfig> {
  const auth = (await getContext(authToken)) as
    | {
        getOpenApiConfiguration?: () => {
          base?: string;
          credentials?: RequestCredentials;
          token: () => Promise<string | undefined>;
        };
      }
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
