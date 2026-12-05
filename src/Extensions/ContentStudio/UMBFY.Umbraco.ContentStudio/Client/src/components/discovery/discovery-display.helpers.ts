import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import {
  entityLabelOrShort,
  type ContentStudioEntityLabel,
} from "../../api/content-studio-entity-labels.js";
import { sourceDisplayLabel } from "../knowledge/knowledge-display.helpers.js";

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

const FIELD_PATH_TERM_KEYS: Record<string, string> = {
  "business.company.companyName": "biFieldCompanyName",
  "business.company.legalName": "biFieldLegalName",
  "business.company.industry": "biFieldIndustry",
  "business.company.categories": "biFieldCompany",
  "business.company.description": "biFieldDescription",
  "business.company.mission": "biFieldMission",
  "business.company.vision": "biFieldVision",
  "business.offerings.products": "biFieldProducts",
  "business.offerings.services": "biFieldServices",
  "business.offerings.expertise": "biFieldExpertise",
  "business.audiences.targetAudiences": "biFieldAudiences",
  "business.audiences.industriesServed": "biFieldAudiences",
  "business.markets.countries": "biFieldMarkets",
  "business.markets.regions": "biFieldMarkets",
  "business.positioning.differentiators": "biFieldObjectives",
  "business.positioning.businessObjectives": "biFieldObjectives",
  "business.positioning.marketingObjectives": "biFieldObjectives",
  "business.company.contact.email": "biFieldEmail",
  "business.company.contact.phone": "biFieldPhone",
  "business.company.contact.websiteUrl": "biFieldWebsite",
  "business.company.contact.address": "biFieldAddress",
  "business.claims.verifiedFacts": "biFieldVerified",
  "business.claims.approvedClaims": "biFieldApproved",
  "business.claims.prohibitedClaims": "biFieldProhibited",
  "brand.identity.brandName": "biFieldBrandName",
  "brand.identity.tagline": "biFieldTagline",
  "brand.voice.personality": "biFieldVoice",
  "brand.voice.toneOfVoice": "biFieldTone",
  "brand.voice.writingStyle": "biFieldWritingStyle",
  "brand.voice.preferredTerminology": "biFieldPreferredTerms",
  "brand.voice.restrictedTerminology": "biFieldRestrictedTerms",
  "brand.guidelines.seoGuidelines": "biFieldSeo",
  "brand.guidelines.contentLengthPreferences": "biFieldContentLength",
  "brand.guidelines.callsToAction": "biFieldExamples",
  "brand.guidelines.exampleApprovedContent": "biFieldExamples",
};

const EVIDENCE_TERM_KEYS: Record<string, string> = {
  SourceSupported: "biDiscoveryEvidenceSourceSupported",
  Inferred: "biDiscoveryEvidenceInferred",
  ConflictingEvidence: "biDiscoveryEvidenceConflicting",
  MissingInformation: "biDiscoveryEvidenceMissing",
  UserSupplied: "biDiscoveryEvidenceUserSupplied",
};

const REVIEW_STATUS_TERM_KEYS: Record<string, string> = {
  Pending: "biDiscoveryReviewPending",
  Accepted: "biDiscoveryReviewAccepted",
  Edited: "biDiscoveryReviewEdited",
  Rejected: "biDiscoveryReviewRejected",
  Applied: "biDiscoveryReviewApplied",
  Stale: "biDiscoveryReviewStale",
  Failed: "biDiscoveryReviewFailed",
};

const PROPOSAL_STATE_TERM_KEYS: Record<string, string> = {
  ReadyForReview: "biDiscoveryProposalReady",
  PartiallyAccepted: "biDiscoveryProposalPartial",
  Rejected: "biDiscoveryProposalRejected",
  Applied: "biDiscoveryProposalApplied",
  Stale: "biDiscoveryProposalStale",
  Failed: "biDiscoveryProposalFailed",
};

export function discoveryScopeLabel(localizeTerm: (key: string) => string, scope: string): string {
  const term = SCOPE_TERM_KEYS[scope];
  return term ? localizeTerm(`contentStudio_${term}`) : scope;
}

export function discoveryFieldLabel(localizeTerm: (key: string) => string, fieldPath: string): string {
  const term = FIELD_PATH_TERM_KEYS[fieldPath];
  return term ? localizeTerm(`contentStudio_${term}`) : fieldPath;
}

export function discoveryEvidenceLabel(localizeTerm: (key: string) => string, evidenceClass: string): string {
  const term = EVIDENCE_TERM_KEYS[evidenceClass];
  return term ? localizeTerm(`contentStudio_${term}`) : evidenceClass;
}

export function discoveryReviewStatusLabel(localizeTerm: (key: string) => string, status: string): string {
  const term = REVIEW_STATUS_TERM_KEYS[status];
  return term ? localizeTerm(`contentStudio_${term}`) : status;
}

export function discoveryProposalStateLabel(localizeTerm: (key: string) => string, state: string): string {
  const term = PROPOSAL_STATE_TERM_KEYS[state];
  return term ? localizeTerm(`contentStudio_${term}`) : state;
}

export function discoveryOperationLabel(localizeTerm: (key: string) => string, operationType: string): string {
  if (operationType === "append") return localizeTerm("contentStudio_biDiscoveryOpAppend");
  if (operationType === "set") return localizeTerm("contentStudio_biDiscoveryOpSet");
  return operationType;
}

export function discoveryDocumentKindLabel(localizeTerm: (key: string) => string, documentKind: string): string {
  if (documentKind === "brand") return localizeTerm("contentStudio_biTabBrand");
  if (documentKind === "business") return localizeTerm("contentStudio_biTabBusiness");
  return documentKind;
}

export function formatDiscoveryValue(value: string | null | undefined, emptyTerm: string): string {
  const text = value?.trim();
  return text ? text : emptyTerm;
}

export function sourceLabelForIds(
  localizeTerm: (key: string) => string,
  labels: Record<string, ContentStudioEntityLabel>,
  sources: KnowledgeSourceView[],
  sourceIds: string[],
): string {
  if (!sourceIds.length) return localizeTerm("contentStudio_biDiscoveryNoSources");
  const byId = new Map(sources.map((s) => [s.id, s]));
  return sourceIds
    .map((id) => {
      const source = byId.get(id);
      return source ? sourceDisplayLabel(localizeTerm, labels, source) : localizeTerm("contentStudio_biDiscoveryUnknownSource");
    })
    .join(", ");
}

export function siteLabel(labels: Record<string, ContentStudioEntityLabel>, siteRootKey: string): string {
  return entityLabelOrShort(labels, siteRootKey);
}

export function evidenceBadgeColor(evidenceClass: string): "default" | "positive" | "warning" | "danger" {
  switch (evidenceClass) {
    case "SourceSupported":
      return "positive";
    case "Inferred":
      return "default";
    case "ConflictingEvidence":
      return "danger";
    case "MissingInformation":
      return "warning";
    default:
      return "default";
  }
}