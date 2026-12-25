const SCOPE_TERM_KEYS: Record<string, string> = {
  company: "biDiscoveryScopeCompany",
  "products-services": "biDiscoveryScopeProductsServices",
  expertise: "biDiscoveryScopeExpertise",
  audiences: "biDiscoveryScopeAudiences",
  "industries-markets": "biDiscoveryScopeIndustriesMarkets",
  positioning: "biDiscoveryScopePositioning",
  objectives: "biDiscoveryScopeObjectives",
  "brand-identity": "biDiscoveryScopeBrandIdentity",
  "brand-voice": "biDiscoveryScopeBrandVoice",
  "seo-context": "biDiscoveryScopeSeo",
  contact: "biDiscoveryScopeContact",
  "approved-claims-review": "biDiscoveryScopeClaimsReview",
  "missing-information": "biDiscoveryScopeMissingInfo",
};

const PROPOSAL_STATE_TERM_KEYS: Record<string, string> = {
  ReadyForReview: "biDiscoveryProposalReady",
  PartiallyAccepted: "biDiscoveryProposalPartial",
  PartiallyApplied: "biDiscoveryProposalPartial",
  Rejected: "biDiscoveryProposalRejected",
  Applied: "biDiscoveryProposalApplied",
  Stale: "biDiscoveryProposalStale",
  Failed: "biDiscoveryProposalFailed",
};

export function discoveryScopeLabel(localizeTerm: (key: string) => string, scope: string): string {
  const term = SCOPE_TERM_KEYS[scope];
  return term ? localizeTerm(`contentStudio_${term}`) : scope;
}

export function discoveryProposalStateLabel(localizeTerm: (key: string) => string, state: string): string {
  const term = PROPOSAL_STATE_TERM_KEYS[state];
  return term ? localizeTerm(`contentStudio_${term}`) : state;
}
