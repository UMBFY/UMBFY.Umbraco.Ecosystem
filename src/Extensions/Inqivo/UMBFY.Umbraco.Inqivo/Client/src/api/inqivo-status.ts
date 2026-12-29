import { INQIVO_PACKAGE_ID, INQIVO_STATUS_PATH } from "../constants.js";

export interface InqivoStatus {
  packageId: string;
  name: string;
  version: string;
  state: "foundation";
}

export interface InqivoAuthConfig {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
}

export type StatusErrorKind = "unauthorized" | "forbidden" | "failed";

export class StatusError extends Error {
  constructor(readonly kind: StatusErrorKind) {
    super(kind);
    this.name = "InqivoStatusError";
  }
}

export function statusErrorKind(error: unknown): StatusErrorKind {
  return error instanceof StatusError ? error.kind : "failed";
}

function isStatus(value: unknown): value is InqivoStatus {
  if (!value || typeof value !== "object") return false;
  const data = value as Record<string, unknown>;
  return data.packageId === INQIVO_PACKAGE_ID
    && data.name === "Inqivo"
    && typeof data.version === "string" && data.version.trim().length > 0
    && data.state === "foundation";
}

export async function fetchInqivoStatus(
  config: InqivoAuthConfig,
  signal: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<InqivoStatus> {
  const token = await config.token();
  signal.throwIfAborted();
  if (!token) throw new StatusError("unauthorized");
  const response = await fetchImpl(`${(config.base ?? "").replace(/\/$/, "")}${INQIVO_STATUS_PATH}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers: { Accept: "application/json", Authorization: `Bearer ${token}` },
    signal,
    cache: "no-store",
  });
  if (response.status === 401) throw new StatusError("unauthorized");
  if (response.status === 403) throw new StatusError("forbidden");
  if (!response.ok) throw new StatusError("failed");
  const data: unknown = await response.json();
  if (!isStatus(data)) throw new StatusError("failed");
  return data;
}
