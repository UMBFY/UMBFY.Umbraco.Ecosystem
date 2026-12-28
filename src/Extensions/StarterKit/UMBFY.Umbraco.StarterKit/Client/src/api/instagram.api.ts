import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

export type InstagramConnectionStatus = "Disconnected" | "Connected" | "Expired" | "Revoked" | "Error" | number;

export interface InstagramIntegrationStatus {
  oAuthConfigured: boolean;
  appId?: string | null;
  redirectUri?: string | null;
  syncIntervalMinutes: number;
  cacheRetentionHours: number;
}

export interface InstagramWebsiteResolve {
  websiteId?: string | null;
  websiteName?: string | null;
  siteSettingsId?: string | null;
}

export interface InstagramConnectionSummary {
  connectionId: string;
  websiteId: string;
  username: string;
  displayName?: string | null;
  profilePictureUrl?: string | null;
  status: InstagramConnectionStatus;
  tokenExpiresAt?: string | null;
  lastSuccessfulSync?: string | null;
  lastError?: string | null;
  mode: string;
  hasToken: boolean;
}

export interface InstagramOAuthStartResponse {
  authorizeUrl: string;
  state: string;
}

const PATH = "instagram";

export const fetchInstagramStatus = (getConfig: StarterKitAuthConfigProvider) =>
  starterKitFetch<InstagramIntegrationStatus>(getConfig, `${PATH}/status`);

export const resolveInstagramWebsite = (getConfig: StarterKitAuthConfigProvider, siteSettingsId: string) =>
  starterKitFetch<InstagramWebsiteResolve>(
    getConfig,
    `${PATH}/resolve?siteSettingsId=${encodeURIComponent(siteSettingsId)}`,
  );

export const listInstagramConnections = (getConfig: StarterKitAuthConfigProvider, websiteId: string) =>
  starterKitFetch<InstagramConnectionSummary[]>(
    getConfig,
    `${PATH}/connections?websiteId=${encodeURIComponent(websiteId)}`,
  );

export const connectInstagramManual = (
  getConfig: StarterKitAuthConfigProvider,
  websiteId: string,
  accessToken: string,
) =>
  starterKitFetch<InstagramConnectionSummary>(getConfig, `${PATH}/connections/manual`, {
    method: "POST",
    body: JSON.stringify({ websiteId, accessToken }),
  });

export const startInstagramOAuth = (
  getConfig: StarterKitAuthConfigProvider,
  websiteId: string,
  siteSettingsId?: string,
) =>
  starterKitFetch<InstagramOAuthStartResponse>(getConfig, `${PATH}/oauth/start`, {
    method: "POST",
    body: JSON.stringify({ websiteId, siteSettingsId: siteSettingsId ?? null }),
  });

export const refreshInstagramFeed = (
  getConfig: StarterKitAuthConfigProvider,
  connectionId: string,
  websiteId: string,
) =>
  starterKitFetch<InstagramConnectionSummary>(
    getConfig,
    `${PATH}/connections/${encodeURIComponent(connectionId)}/refresh?websiteId=${encodeURIComponent(websiteId)}`,
    { method: "POST" },
  );

export const disconnectInstagram = (
  getConfig: StarterKitAuthConfigProvider,
  connectionId: string,
  websiteId: string,
) =>
  starterKitFetch<void>(
    getConfig,
    `${PATH}/connections/${encodeURIComponent(connectionId)}?websiteId=${encodeURIComponent(websiteId)}`,
    { method: "DELETE" },
  );

export function statusLabel(status: InstagramConnectionStatus): string {
  if (typeof status === "number") {
    return ["Disconnected", "Connected", "Expired", "Revoked", "Error"][status] ?? "Unknown";
  }
  return String(status);
}

export function isConnected(status: InstagramConnectionStatus): boolean {
  return status === "Connected" || status === 1;
}
