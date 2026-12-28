import {
  applyAcceptedBusinessDiscovery,
  applyBusinessDiscoveryDecisions,
  reconcileBusinessDiscoveryApply,
  type BusinessDiscoveryItemDecision,
  type BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import type { ContentStudioAuthConfig } from "../../api/content-studio-http.js";

/**
 * Stores the choices and adds the chosen suggestions to the profile. The server keeps these apart, but for a person
 * it is one step. Without a profile revision only the choices are stored, which is how suggestions are dismissed.
 */
export async function addSuggestions(
  proposal: BusinessDiscoveryProposalView,
  decisions: BusinessDiscoveryItemDecision[],
  profileRevision: number | undefined,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<BusinessDiscoveryProposalView> {
  const decided = await applyBusinessDiscoveryDecisions(
    proposal.profileId,
    proposal.id,
    { expectedRevision: proposal.revision, decisions },
    getConfig,
    signal,
  );
  if (profileRevision === undefined) return decided;
  const added = await applyAcceptedBusinessDiscovery(
    proposal.profileId,
    proposal.id,
    { expectedRevision: decided.revision, expectedProfileRevision: profileRevision },
    getConfig,
    signal,
  );
  // The profile was stored but the list of suggestions was not updated. The server finishes that when it is asked.
  return added.state === "NeedsReconciliation"
    ? reconcileBusinessDiscoveryApply(proposal.profileId, proposal.id, added.revision, getConfig, signal)
    : added;
}
