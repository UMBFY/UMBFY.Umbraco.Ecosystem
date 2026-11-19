import { API_ROOT, requestJson, type GetConfig } from "./request.js";
import type { ConnectionProbeDto, EnvironmentDto } from "./environments.api.js";

export type PairingCodeDto = {
  code: string;
  identity: string;
  environmentType: string;
  baseUrl: string;
  expiresUtc: string;
  credentialReference: string;
  /** Non-fatal issues to show next to the code (plain HTTP, loopback URL, placeholder identity). */
  warnings: string[];
};

export type PairingRedeemDto = {
  environment?: EnvironmentDto | null;
  probe?: ConnectionProbeDto | null;
  replacedExisting: boolean;
  routeIds: string[];
  /** Set when requested promotion routes could not be created. */
  routeWarning?: string | null;
};

/** Issues a code on this environment. Run on the site that will be read. */
export function issuePairingCode(
  getConfig: GetConfig,
  body: { baseUrl?: string; lifetimeMinutes?: number } = {},
  signal?: AbortSignal,
): Promise<PairingCodeDto> {
  return requestJson<PairingCodeDto>(
    getConfig,
    `${API_ROOT}/pairing/code`,
    { method: "POST", body: JSON.stringify(body) },
    signal,
  );
}

/** Redeems a pasted code on the managing environment. */
export function redeemPairingCode(
  getConfig: GetConfig,
  body: {
    code: string;
    name?: string;
    createRouteFromLocal?: boolean;
    createRouteToLocal?: boolean;
  },
  signal?: AbortSignal,
): Promise<PairingRedeemDto> {
  return requestJson<PairingRedeemDto>(
    getConfig,
    `${API_ROOT}/pairing/redeem`,
    { method: "POST", body: JSON.stringify(body) },
    signal,
  );
}

export const PAIRING_CODE_PREFIX = "UMBFY-EM1.";

/** Client-side shape check so an obvious mis-paste is caught before a round trip. */
export function looksLikePairingCode(value: string): boolean {
  return value.replace(/\s+/g, "").toUpperCase().startsWith(PAIRING_CODE_PREFIX);
}
