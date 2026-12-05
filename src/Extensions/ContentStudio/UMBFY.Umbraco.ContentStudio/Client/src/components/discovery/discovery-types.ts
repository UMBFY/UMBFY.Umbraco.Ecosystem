import type {
  BusinessDiscoveryPreflightResult,
  BusinessDiscoveryProposalSummaryView,
  BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import type { GenerationJobView } from "../../api/content-studio-jobs.api.js";
import type { AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";

export type BiDiscoveryNotifyKind = "message" | "validation" | "forbidden" | "conflict" | "failed";

export interface BiDiscoveryNotifyDetail {
  kind: BiDiscoveryNotifyKind;
  text?: string;
}

export type DiscoveryDecision = "accept" | "reject" | "edit";

export interface DiscoveryLocalDecision {
  decision: DiscoveryDecision;
  editedValue?: string;
}

export interface DiscoverySetupState {
  siteRootKey: string;
  culture: string;
  scopes: Set<string>;
  sourceIds: Set<string>;
  manualSourceIds: Set<string>;
  includeCurrentDocuments: boolean;
  providerConnectionId: string;
  modelId: string;
}

export interface DiscoveryUiSnapshot {
  scopes: string[];
  sources: KnowledgeSourceView[];
  connections: AiConnectionView[];
  preflight?: BusinessDiscoveryPreflightResult;
  consentAcknowledged: boolean;
  job?: GenerationJobView;
  jobPolling: boolean;
  proposals: BusinessDiscoveryProposalSummaryView[];
  proposal?: BusinessDiscoveryProposalView;
  localDecisions: Record<string, DiscoveryLocalDecision>;
  applySummary?: BusinessDiscoveryProposalView;
}