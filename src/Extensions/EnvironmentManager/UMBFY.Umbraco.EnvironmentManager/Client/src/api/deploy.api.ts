import type { ComparisonDifferenceDto } from "./comparisons.api.js";
import type { DeploymentDto } from "./deployments.api.js";
import { API_ROOT, requestJson, type GetConfig } from "./request.js";

export type DeploymentRule = "Direct" | "Confirm" | "Approval";

export type DeployPreviewDto = {
  /** Missing when the two sites could not be compared. */
  comparisonId?: string | null;
  rule: DeploymentRule;
  /** Why nothing can be deployed at the moment. */
  refusalReason?: string | null;
  unchangedCount: number;
  differences: ComparisonDifferenceDto[];
  /** What to know before overwriting an item, by the stable key of its difference. */
  warnings?: Record<string, string>;
};

/** Documents and media to deploy, by key. The empty key is the root of the tree. */
export type DeployContentDto = {
  documents: string[];
  media: string[];
  descendants: boolean;
  linkedMedia: boolean;
};

export type DeployStatus =
  | "Refused"
  | "ReviewAgain"
  | "ConfirmationRequired"
  | "WaitingForApproval"
  | "Deployed"
  | "Failed";

export type DeployOutcomeDto = {
  status: DeployStatus;
  message: string;
  reasons: string[];
  planId?: string | null;
  approvalRequestId?: string | null;
  deployment?: DeploymentDto | null;
  verification?: { status: string } | null;
};

export type PendingDeploymentDto = {
  approvalRequestId: string;
  status: "Pending" | "Approved";
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  requestedBy: string;
  requestedUtc: string;
  minimumApprovals: number;
  receivedApprovals: number;
  destructiveAcknowledgementRequired: boolean;
  criticalAcknowledgementRequired: boolean;
  changes: string[];
};

const post = <T>(getConfig: GetConfig, path: string, body: unknown, signal?: AbortSignal): Promise<T> =>
  requestJson<T>(getConfig, `${API_ROOT}/${path}`, { method: "POST", body: JSON.stringify(body) }, signal);

/** Reads both sites as they are now. Changes nothing. */
export function previewDeploy(
  getConfig: GetConfig,
  body: { sourceEnvironmentId: string; targetEnvironmentId: string; content?: DeployContentDto },
  signal?: AbortSignal,
): Promise<DeployPreviewDto> {
  return post(getConfig, "deploy/preview", body, signal);
}

/** Deploys the picked differences, as far as the target's rule allows. */
export function deploy(
  getConfig: GetConfig,
  body: { comparisonId: string; differenceKeys: string[]; confirmed: boolean },
): Promise<DeployOutcomeDto> {
  return post(getConfig, "deploy", body);
}

export function deployApproved(getConfig: GetConfig, approvalRequestId: string): Promise<DeployOutcomeDto> {
  return post(getConfig, `deploy/approved/${approvalRequestId}`, {});
}

export function fetchPendingDeployments(getConfig: GetConfig, signal?: AbortSignal): Promise<PendingDeploymentDto[]> {
  return requestJson(getConfig, `${API_ROOT}/deploy/pending`, undefined, signal);
}

export function approveDeployment(getConfig: GetConfig, pending: PendingDeploymentDto): Promise<unknown> {
  return post(getConfig, `approval-requests/${pending.approvalRequestId}/approve`, {
    // The dialog listed the changes and named these risks; saying yes to it is the acknowledgement.
    destructiveAcknowledged: pending.destructiveAcknowledgementRequired,
    criticalRiskAcknowledged: pending.criticalAcknowledgementRequired,
  });
}

export function rejectDeployment(getConfig: GetConfig, approvalRequestId: string, reason: string): Promise<unknown> {
  return post(getConfig, `approval-requests/${approvalRequestId}/reject`, { reason });
}
