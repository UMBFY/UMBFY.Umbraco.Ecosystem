import type { AiConnectionView, AiConsentView } from "../../api/content-studio-ai-connections.api.js";
import type { SemanticMappingView } from "../../api/content-studio-mappings.api.js";

export const STUDIO_EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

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

/** Credential readiness used by generation readiness (Configured | NotRequired). */
export function isCredentialReady(connection: AiConnectionView): boolean {
  const state = (connection.credentialState ?? "").trim();
  return state === "Configured" || state === "NotRequired";
}

/**
 * True when an eligible connection for the site also has usable credentials and an installed provider.
 * Never treat enabled+providerInstalled alone as ready.
 */
export function isAiConnectionOperationallyReady(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): boolean {
  return selectEligibleConnectionsForSite(connections, siteRootKey).some(
    (c) => c.providerInstalled && isCredentialReady(c),
  );
}

/** First eligible operational connection for consent matching. */
export function pickEligibleConnection(
  connections: readonly AiConnectionView[],
  siteRootKey: string | undefined,
): AiConnectionView | undefined {
  return selectEligibleConnectionsForSite(connections, siteRootKey).find(
    (c) => c.providerInstalled && isCredentialReady(c),
  );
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
  const connection = connectionId.trim().toLowerCase();
  const site = (siteRootKey ?? "").trim().toLowerCase();
  if (!connection) return false;
  return consents.some((c) => {
    if (!c.active || c.revoked) return false;
    if ((c.connectionId ?? "").trim().toLowerCase() !== connection) return false;
    const consentSite = (c.siteRootKey ?? "").trim().toLowerCase();
    if (!consentSite || consentSite === STUDIO_EMPTY_GUID) return true;
    if (!site) return false;
    return consentSite === site;
  });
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
