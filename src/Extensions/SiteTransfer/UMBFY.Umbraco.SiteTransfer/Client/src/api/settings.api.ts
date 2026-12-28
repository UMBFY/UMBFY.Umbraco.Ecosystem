import type { DeploymentRule } from "./deploy.api.js";
import { API_ROOT, requestJson, type GetConfig } from "./request.js";

/** Where an effective setting value came from. */
export type SettingSource = "Default" | "Configuration" | "Database";

export type EffectiveSettingDto = {
  key: string;
  value: unknown;
  source: SettingSource;
  sourceLabel: string;
  /** False when appsettings pins the value, so the field renders read-only. */
  isEditable: boolean;
};

export type LocalSettingsDto = {
  displayName?: string | null;
  localIdentity: string;
  localEnvironmentType: string;
  nodeInstanceIdentity?: string | null;
  allowHttpForLocalhost: boolean;
  allowPrivateNetworkEndpoints: boolean;
  connectionTimeoutSeconds: number;
  snapshotRetentionCount: number;
  requireConfirmedClusterTopologyForMutation: boolean;
  suggestedIdentity: string;
  environmentTypes: string[];
  settings: EffectiveSettingDto[];
  updatedUtc?: string | null;
  updatedBy?: string | null;
  /** A key that can deploy here. */
  hasInboundKey: boolean;
  hasInboundReadKey: boolean;
  allowInboundDeployments: boolean;
  requesterCanApproveOwnPlan: boolean;
  /** By environment type. */
  deploymentRules: Record<string, DeploymentRule>;
};

/** Only the members present are changed; an empty string clears a text value. */
export type SaveLocalSettingsDto = {
  displayName?: string | null;
  localIdentity?: string | null;
  localEnvironmentType?: string | null;
  nodeInstanceIdentity?: string | null;
  allowHttpForLocalhost?: boolean | null;
  allowPrivateNetworkEndpoints?: boolean | null;
  connectionTimeoutSeconds?: number | null;
  snapshotRetentionCount?: number | null;
  requireConfirmedClusterTopologyForMutation?: boolean | null;
  allowInboundDeployments?: boolean;
  requesterCanApproveOwnPlan?: boolean;
  deploymentRules?: Record<string, DeploymentRule>;
};

export function fetchLocalSettings(
  getConfig: GetConfig,
  signal?: AbortSignal,
): Promise<LocalSettingsDto> {
  return requestJson<LocalSettingsDto>(getConfig, `${API_ROOT}/settings`, undefined, signal);
}

export function saveLocalSettings(
  getConfig: GetConfig,
  body: SaveLocalSettingsDto,
  signal?: AbortSignal,
): Promise<LocalSettingsDto> {
  return requestJson<LocalSettingsDto>(
    getConfig,
    `${API_ROOT}/settings`,
    { method: "PUT", body: JSON.stringify(body) },
    signal,
  );
}

/** Looks up one key's provenance, for the "managed in appsettings" hints. */
export function settingFor(
  settings: LocalSettingsDto | undefined,
  key: string,
): EffectiveSettingDto | undefined {
  return settings?.settings.find((s) => s.key === key);
}

export function isPinnedByConfiguration(
  settings: LocalSettingsDto | undefined,
  key: string,
): boolean {
  return settingFor(settings, key)?.isEditable === false;
}
