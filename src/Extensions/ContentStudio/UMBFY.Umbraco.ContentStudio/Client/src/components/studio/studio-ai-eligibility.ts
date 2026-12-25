import type { AiConnectionView, AiConsentView } from "../../api/content-studio-ai-connections.api.js";
import type { SemanticMappingView } from "../../api/content-studio-mappings.api.js";

export const STUDIO_EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

/** Baseline categories for onboarding operational consent (mirrors generation + BI context). */
export const ONBOARDING_CONSENT_CATEGORIES_BASELINE = [
  "mapped-text-fields",
  "business-knowledge-text",
] as const;

/** Bound how many document types we evaluate for mapping readiness. */
export const ONBOARDING_MAPPING_TYPE_LIMIT = 8;

/** Bound inventory sample used to discover relevant document types. */
export const ONBOARDING_INVENTORY_SAMPLE_TAKE = 50;

/**
 * Eligible AI connections for a website — mirrors GenerationWorkspaceService /
 * AI Studio selection (enabled + Available + site scope). Does not invent auth.
 */
export function selectEligibleConnectionsForSite(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): AiConnectionView[] {
  const site = (siteRootKey ?? "").trim().toLowerCase();
  return connections.filter((c) => {
    if (!c.enabled) return false;
    if ((c.status ?? "").trim() !== "Available") return false;
    const scope = (c.siteScopeKey ?? "").trim().toLowerCase();
    if (!scope || scope === STUDIO_EMPTY_GUID) return true;
    if (!site) return false;
    return scope === site;
  });
}

/**
 * Configuration-level connections: enabled + installed + site scope.
 * Does not require Available status or credential readiness (distinct from operational).
 */
export function selectConfiguredConnectionsForSite(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): AiConnectionView[] {
  const site = (siteRootKey ?? "").trim().toLowerCase();
  return connections.filter((c) => {
    if (!c.enabled || !c.providerInstalled) return false;
    const scope = (c.siteScopeKey ?? "").trim().toLowerCase();
    if (!scope || scope === STUDIO_EMPTY_GUID) return true;
    if (!site) return false;
    return scope === site;
  });
}

/** Credential readiness used by generation readiness (Configured | NotRequired). */
export function isCredentialReady(connection: AiConnectionView): boolean {
  const state = (connection.credentialState ?? "").trim();
  return state === "Configured" || state === "NotRequired";
}

export function isOperationalConnection(connection: AiConnectionView): boolean {
  return connection.providerInstalled === true && isCredentialReady(connection);
}

/**
 * True when an eligible connection for the site also has usable credentials and an installed provider.
 * Never treat enabled+providerInstalled alone as ready.
 */
export function isAiConnectionOperationallyReady(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): boolean {
  return selectEligibleConnectionsForSite(connections, siteRootKey).some(isOperationalConnection);
}

/** True when a configured (enabled+installed+scoped) connection exists — not necessarily operational. */
export function isAiConnectionConfigured(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): boolean {
  return selectConfiguredConnectionsForSite(connections, siteRootKey).length > 0;
}

/** Operational eligible connections (Available + credentials + installed). */
export function listOperationalConnections(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): AiConnectionView[] {
  return selectEligibleConnectionsForSite(connections, siteRootKey).filter(isOperationalConnection);
}

/** @deprecated Prefer listOperationalConnections — first connection is not the only usable one. */
export function pickEligibleConnection(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): AiConnectionView | undefined {
  return listOperationalConnections(connections, siteRootKey)[0];
}

/**
 * Active consent for the given connection + website (site-specific or installation-wide).
 * Consent for another connection must not satisfy readiness.
 */
export function hasActiveConsentForConnectionSite(
  consents: readonly AiConsentView[],
  connectionId: string,
  siteRootKey: string | undefined,
): boolean {
  return findActiveConsentsForConnectionSite(consents, connectionId, siteRootKey).length > 0;
}

export function findActiveConsentsForConnectionSite(
  consents: readonly AiConsentView[],
  connectionId: string,
  siteRootKey: string | undefined,
): AiConsentView[] {
  const connection = connectionId.trim().toLowerCase();
  const site = (siteRootKey ?? "").trim().toLowerCase();
  if (!connection) return [];
  return consents.filter((c) => {
    if (!c.active || c.revoked) return false;
    if ((c.connectionId ?? "").trim().toLowerCase() !== connection) return false;
    const consentSite = (c.siteRootKey ?? "").trim().toLowerCase();
    if (!consentSite || consentSite === STUDIO_EMPTY_GUID) return true;
    if (!site) return false;
    return consentSite === site;
  });
}

/** True when consent covers every required data category for the intended operation. */
export function consentCoversCategories(
  consent: AiConsentView,
  requiredCategories: readonly string[],
): boolean {
  const have = new Set((consent.dataCategories ?? []).map((c) => String(c).trim().toLowerCase()).filter(Boolean));
  return requiredCategories.every((required) => have.has(required.trim().toLowerCase()));
}

/**
 * True when any operational eligible connection has active site consent covering the required categories.
 * Does not assume the first eligible connection is the only usable one.
 */
export function hasOperationalConsentForAnyEligibleConnection(
  connections: readonly AiConnectionView[],
  consents: readonly AiConsentView[],
  siteRootKey: string | undefined,
  requiredCategories: readonly string[] = ONBOARDING_CONSENT_CATEGORIES_BASELINE,
): boolean {
  return listOperationalConnections(connections, siteRootKey).some((connection) =>
    findActiveConsentsForConnectionSite(consents, connection.id, siteRootKey).some((consent) =>
      consentCoversCategories(consent, requiredCategories),
    ),
  );
}

/** Confirmed write-eligible mappings only (never suggestions). */
export function countWriteEligibleMappings(mappings: readonly SemanticMappingView[]): number {
  return mappings.filter((m) => m.isWriteEligible === true).length;
}

export function countSuggestedMappings(mappings: readonly SemanticMappingView[]): number {
  return mappings.filter((m) => {
    const confidence = String(m.confidence ?? "").toLowerCase();
    return confidence === "suggested" || (!m.isWriteEligible && confidence === "suggested");
  }).length;
}

export function countInvalidMappings(mappings: readonly SemanticMappingView[]): number {
  return mappings.filter((m) => {
    const status = String(m.status ?? "").toLowerCase();
    return status === "broken" || status === "ambiguous" || status === "needsreview";
  }).length;
}

/**
 * Resolve content-type keys that appear in the selected website inventory (bounded).
 * Never silently falls back to schema.documentTypes[0].
 */
export function selectRelevantDocumentTypeKeys(input: {
  schemaDocumentTypes: readonly { key: string; alias: string }[];
  inventoryAliases: readonly string[];
  limit?: number;
}): { keys: string[]; truncated: boolean; unresolvedAliases: string[] } {
  const byAlias = new Map(
    input.schemaDocumentTypes.map((t) => [(t.alias ?? "").trim().toLowerCase(), t.key] as const),
  );
  const seen = new Set<string>();
  const keys: string[] = [];
  const unresolvedAliases: string[] = [];
  for (const raw of input.inventoryAliases) {
    const alias = (raw ?? "").trim();
    if (!alias) continue;
    const lower = alias.toLowerCase();
    if (seen.has(lower)) continue;
    seen.add(lower);
    const key = byAlias.get(lower);
    if (key) keys.push(key);
    else unresolvedAliases.push(alias);
  }
  const limit = input.limit ?? ONBOARDING_MAPPING_TYPE_LIMIT;
  return {
    keys: keys.slice(0, limit),
    truncated: keys.length > limit,
    unresolvedAliases,
  };
}

export function isActiveBusinessProfileStatus(status: string | undefined | null): boolean {
  return (status ?? "").trim().toLowerCase() === "active";
}

export function normalizeBusinessProfileStatus(
  status: string | undefined | null,
): "Draft" | "Active" | "Archived" | "missing" {
  const value = (status ?? "").trim().toLowerCase();
  if (value === "active") return "Active";
  if (value === "draft") return "Draft";
  if (value === "archived") return "Archived";
  return "missing";
}
