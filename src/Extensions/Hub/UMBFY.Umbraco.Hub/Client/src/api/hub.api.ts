export type HubPackageStatus = "Active" | "Warning" | "Error" | "Disabled";

export interface HubPackageDto {
  id: string;
  name: string;
  description: string;
  version: string;
  icon?: string | null;
  documentationUrl?: string | null;
  status: HubPackageStatus | string;
  capabilities: string[];
  licenseStatus?: string | null;
  licensePlan?: string | null;
  licenseSites?: number | null;
  manageSubscriptionUrl?: string | null;
  updateStatus?: string | null;
  latestCompatibleVersion?: string | null;
  updateReason?: string | null;
  releaseNotesSummary?: string | null;
  securityUpdateAvailable?: boolean;
  criticalUpdateAvailable?: boolean;
  breakingChange?: boolean;
  updateStatusAvailable?: boolean;
  updateLastCheckedUtc?: string | null;
}

export interface HubPackagesResponseDto {
  items: HubPackageDto[];
  total: number;
}

export interface HubSummaryDto {
  hubVersion: string;
  installedPackageCount: number;
  activePackageCount: number;
  warningPackageCount: number;
  errorPackageCount: number;
  disabledPackageCount: number;
  portalBaseUrl?: string | null;
  isConnected?: boolean;
  /** The site may connect (UMBFY:Ecosystem:Enabled is not false). */
  connectionAvailable?: boolean;
  /** This user may connect it now: available, not connected, and an administrator. */
  canConnect?: boolean;
  isDevelopmentHost?: boolean;
  organizationId?: string | null;
  installationId?: string | null;
  portalLicensesUrl?: string | null;
  portalUpdatesUrl?: string | null;
  portalSupportUrl?: string | null;
  portalInstallationsUrl?: string | null;
}

export interface HubConfigurationListItemDto {
  packageId: string;
  name: string;
  description?: string | null;
  icon?: string | null;
  canConfigure: boolean;
}

export interface HubConfigurationListDto {
  items: HubConfigurationListItemDto[];
  total: number;
}

export interface HubConfigurationSelectOptionDto {
  value: string;
  label: string;
}

export interface HubConfigurationFieldDto {
  key: string;
  label: string;
  description?: string | null;
  type: string;
  required: boolean;
  readOnly: boolean;
  sensitive: boolean;
  min?: number | null;
  max?: number | null;
  options?: HubConfigurationSelectOptionDto[] | null;
}

export interface HubConfigurationCategoryDto {
  id: string;
  name: string;
  description?: string | null;
  fields: HubConfigurationFieldDto[];
}

export interface HubConfigurationDetailDto {
  packageId: string;
  title: string;
  description?: string | null;
  customElement?: string | null;
  canConfigure: boolean;
  categories: HubConfigurationCategoryDto[];
  values: Record<string, unknown>;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

const UPDATE_STATUS_LABELS: Record<string, string> = {
  Current: "Up to date",
  UpdateAvailable: "Update available",
  PreviewAvailable: "Preview available",
  Unsupported: "No longer supported",
  Incompatible: "Not compatible with this Umbraco version",
  UnknownVersion: "Version not recognised",
  PackageNotRegistered: "Not listed in the UMBFY portal yet",
  Unavailable: "Update check unavailable",
};

/** The portal's update status (e.g. "PackageNotRegistered") as words an editor understands. */
export function describeUpdateStatus(status: string | null | undefined): string {
  if (!status) return "Unknown";
  return UPDATE_STATUS_LABELS[status] ?? status.replace(/([a-z])([A-Z])/g, "$1 $2");
}

export type HubAuthConfigProvider = () => Promise<AuthConfig>;

/** The sentence the Hub's API gives with a refusal (`{ "error": "…" }`), if there is one. */
async function readError(response: Response): Promise<string | undefined> {
  try {
    const body = (await response.json()) as { error?: unknown };
    return typeof body?.error === "string" && body.error.trim() ? body.error : undefined;
  } catch {
    return undefined;
  }
}

async function hubFetch<T>(
  getConfig: HubAuthConfigProvider,
  path: string,
  init?: RequestInit,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/hub/${path}`, {
    method: init?.method ?? "GET",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...(init?.headers ?? {}),
    },
    body: init?.body,
    signal: init?.signal,
  });

  if (!response.ok) {
    const error = new Error((await readError(response)) ?? `UMBFY Hub request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as T;
}

export async function fetchHubPackages(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubPackagesResponseDto> {
  const packages = await hubFetch<HubPackagesResponseDto>(getConfig, "packages", { signal });
  // Every page already stands under UMBFY, so "UMBFY Hub" reads "Hub".
  return { ...packages, items: packages.items.map((p) => ({ ...p, name: p.name.replace(/^UMBFY\s+/i, "") })) };
}

export function fetchHubPackage(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubPackageDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubPackageDto>(getConfig, `packages/${encoded}`, { signal });
}

export async function fetchHubSummary(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubSummaryDto> {
  const raw = await hubFetch<Record<string, unknown>>(getConfig, "summary", { signal });
  return normalizeSummary(raw);
}

export interface HubActivationStartDto {
  activationRequestId?: string | null;
  activationUrl: string;
  expiresUtc?: string | null;
  status?: string | null;
}

export interface HubActivationStatusDto {
  installationId?: string | null;
  organizationId?: string | null;
  isConnected: boolean;
  status: string;
  pendingExpiresUtc?: string | null;
}

export async function startHubActivation(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubActivationStartDto> {
  const raw = await hubFetch<Record<string, unknown>>(getConfig, "activation/start", {
    method: "POST",
    body: JSON.stringify({}),
    signal,
  });
  return {
    activationRequestId: (raw.activationRequestId ?? raw.ActivationRequestId ?? null) as string | null,
    activationUrl: String(raw.activationUrl ?? raw.ActivationUrl ?? ""),
    expiresUtc: (raw.expiresUtc ?? raw.ExpiresUtc ?? null) as string | null,
    status: (raw.status ?? raw.Status ?? null) as string | null,
  };
}

export async function fetchHubActivationStatus(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubActivationStatusDto> {
  const raw = await hubFetch<Record<string, unknown>>(getConfig, "activation/status", { signal });
  return {
    installationId: (raw.installationId ?? raw.InstallationId ?? null) as string | null,
    organizationId: (raw.organizationId ?? raw.OrganizationId ?? null) as string | null,
    isConnected: Boolean(raw.isConnected ?? raw.IsConnected ?? false),
    status: String(raw.status ?? raw.Status ?? "Unclaimed"),
    pendingExpiresUtc: (raw.pendingExpiresUtc ?? raw.PendingExpiresUtc ?? null) as string | null,
  };
}

export function fetchHubConfigurationList(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubConfigurationListDto> {
  return hubFetch<HubConfigurationListDto>(getConfig, "configuration", { signal });
}

export function fetchHubConfiguration(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubConfigurationDetailDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubConfigurationDetailDto>(getConfig, `configuration/${encoded}`, { signal });
}

export function saveHubConfiguration(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  values: Record<string, unknown>,
  signal?: AbortSignal,
): Promise<HubConfigurationDetailDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubConfigurationDetailDto>(getConfig, `configuration/${encoded}`, {
    method: "PUT",
    body: JSON.stringify({ values }),
    signal,
  });
}

export type HubFeedbackType = "Bug" | "FeatureRequest" | "GeneralFeedback" | "DocumentationIssue";

export interface HubSupportPackageOptionDto {
  packageId: string;
  name: string;
  version?: string | null;
  documentationUrl?: string | null;
  diagnosticsAvailable: boolean;
}

export interface HubSupportOptionsDto {
  packages: HubSupportPackageOptionDto[];
  feedbackTypes: string[];
  severities: string[];
  categories: string[];
  canSubmitFeedback: boolean;
  canViewSubmissions: boolean;
  canIncludeDiagnostics: boolean;
  /** "Also send this report to UMBFY" can be offered (site not connected, option on). */
  canSendToUmbfy?: boolean;
  availableActions: string[];
}

export interface HubFeedbackSubmitRequest {
  type: HubFeedbackType | string;
  packageId?: string | null;
  title: string;
  description: string;
  stepsToReproduce?: string | null;
  expectedBehavior?: string | null;
  actualBehavior?: string | null;
  severity?: string | null;
  category?: string | null;
  documentationUrl?: string | null;
  suggestedCorrection?: string | null;
  problemUseCase?: string | null;
  proposedImprovement?: string | null;
  expectedBenefit?: string | null;
  includeDiagnostics?: boolean;
  optionalRatingStars?: number | null;
  /** Send this one report to UMBFY although the site is not connected. */
  sendToUmbfy?: boolean;
  contactEmail?: string | null;
}

export interface HubFeedbackDto {
  id: string;
  type: string;
  packageId?: string | null;
  packageVersion?: string | null;
  title: string;
  description: string;
  stepsToReproduce?: string | null;
  expectedBehavior?: string | null;
  actualBehavior?: string | null;
  severity?: string | null;
  category?: string | null;
  documentationUrl?: string | null;
  suggestedCorrection?: string | null;
  problemUseCase?: string | null;
  proposedImprovement?: string | null;
  expectedBenefit?: string | null;
  createdUtc: string;
  updatedUtc?: string | null;
  status: string;
  includeDiagnostics: boolean;
  diagnosticsSnapshotJson?: string | null;
  optionalRatingStars?: number | null;
  submissionMode?: string | null;
  submissionMessage?: string | null;
}

export interface HubFeedbackListDto {
  items: HubFeedbackDto[];
  total: number;
  skip: number;
  take: number;
}

export interface HubRatingDto {
  packageId: string;
  notRated: boolean;
  stars?: number | null;
  comment?: string | null;
  updatedUtc?: string | null;
  submissionMode?: string | null;
  submissionMessage?: string | null;
}

export interface HubDiagnosticsEntryDto {
  key: string;
  label: string;
  value: string;
}

export interface HubDiagnosticsSnapshotDto {
  packageId: string;
  packageName?: string | null;
  generatedUtc: string;
  disclaimer: string;
  entries: HubDiagnosticsEntryDto[];
}

export interface HubDiagnosticsListDto {
  items: HubDiagnosticsSnapshotDto[];
}

export function fetchHubSupportOptions(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubSupportOptionsDto> {
  return hubFetch<HubSupportOptionsDto>(getConfig, "support/options", { signal });
}

export function submitHubFeedback(
  getConfig: HubAuthConfigProvider,
  request: HubFeedbackSubmitRequest,
  signal?: AbortSignal,
): Promise<HubFeedbackDto> {
  return hubFetch<HubFeedbackDto>(getConfig, "feedback", {
    method: "POST",
    body: JSON.stringify(request),
    signal,
  });
}

export function fetchHubFeedbackList(
  getConfig: HubAuthConfigProvider,
  query?: { skip?: number; take?: number; packageId?: string; type?: string },
  signal?: AbortSignal,
): Promise<HubFeedbackListDto> {
  const params = new URLSearchParams();
  if (query?.skip != null) params.set("skip", String(query.skip));
  if (query?.take != null) params.set("take", String(query.take));
  if (query?.packageId) params.set("packageId", query.packageId);
  if (query?.type) params.set("type", query.type);
  const suffix = params.size > 0 ? `?${params.toString()}` : "";
  return hubFetch<HubFeedbackListDto>(getConfig, `feedback${suffix}`, { signal });
}

export function fetchHubFeedback(
  getConfig: HubAuthConfigProvider,
  id: string,
  signal?: AbortSignal,
): Promise<HubFeedbackDto> {
  return hubFetch<HubFeedbackDto>(getConfig, `feedback/${encodeURIComponent(id)}`, { signal });
}

export function fetchHubRating(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubRatingDto> {
  return hubFetch<HubRatingDto>(getConfig, `ratings/${encodeURIComponent(packageId)}`, { signal });
}

export function saveHubRating(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  stars: number,
  comment?: string | null,
  signal?: AbortSignal,
): Promise<HubRatingDto> {
  return hubFetch<HubRatingDto>(getConfig, `ratings/${encodeURIComponent(packageId)}`, {
    method: "PUT",
    body: JSON.stringify({ stars, comment: comment ?? null }),
    signal,
  });
}

export function fetchHubDiagnostics(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubDiagnosticsListDto> {
  return hubFetch<HubDiagnosticsListDto>(getConfig, "diagnostics", { signal });
}

export function fetchHubPackageDiagnostics(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubDiagnosticsSnapshotDto> {
  return hubFetch<HubDiagnosticsSnapshotDto>(
    getConfig,
    `diagnostics/${encodeURIComponent(packageId)}`,
    { signal },
  );
}

/** What the UMBFY header app lists. Built on the server from local caches only, so it never waits on the portal. */
export interface HubNotificationsDto {
  packages: HubPackageDto[];
  isConnected: boolean;
  canConnect: boolean;
  isDevelopmentHost: boolean;
  portalBaseUrl: string | null;
  generatedUtc: string | null;
}

export async function fetchHubNotifications(getConfig: HubAuthConfigProvider, signal?: AbortSignal): Promise<HubNotificationsDto> {
  const raw = await hubFetch<Record<string, unknown>>(getConfig, "notifications", { signal });
  const packages = (raw.packages ?? raw.Packages ?? []) as Array<Record<string, unknown>>;
  return {
    packages: packages.map(normalizePackage),
    canConnect: Boolean(raw.canConnect ?? raw.CanConnect ?? false),
    isConnected: Boolean(raw.isConnected ?? raw.IsConnected ?? false),
    isDevelopmentHost: Boolean(raw.isDevelopmentHost ?? raw.IsDevelopmentHost ?? false),
    portalBaseUrl: (raw.portalBaseUrl ?? raw.PortalBaseUrl ?? null) as string | null,
    generatedUtc: (raw.generatedUtc ?? raw.GeneratedUtc ?? null) as string | null,
  };
}

/** ASP.NET Core default JSON uses camelCase; tolerate PascalCase in tests/mocks. */

export function normalizeSummary(raw: Record<string, unknown>): HubSummaryDto {
  return {
    hubVersion: String(raw.hubVersion ?? raw.HubVersion ?? ""),
    installedPackageCount: Number(raw.installedPackageCount ?? raw.InstalledPackageCount ?? 0),
    activePackageCount: Number(raw.activePackageCount ?? raw.ActivePackageCount ?? 0),
    warningPackageCount: Number(raw.warningPackageCount ?? raw.WarningPackageCount ?? 0),
    errorPackageCount: Number(raw.errorPackageCount ?? raw.ErrorPackageCount ?? 0),
    disabledPackageCount: Number(raw.disabledPackageCount ?? raw.DisabledPackageCount ?? 0),
    portalBaseUrl: (raw.portalBaseUrl ?? raw.PortalBaseUrl ?? null) as string | null,
    isConnected: Boolean(raw.isConnected ?? raw.IsConnected ?? false),
    connectionAvailable: Boolean(raw.connectionAvailable ?? raw.ConnectionAvailable ?? false),
    canConnect: Boolean(raw.canConnect ?? raw.CanConnect ?? false),
    organizationId: (raw.organizationId ?? raw.OrganizationId ?? null) as string | null,
    installationId: (raw.installationId ?? raw.InstallationId ?? null) as string | null,
    portalLicensesUrl: (raw.portalLicensesUrl ?? raw.PortalLicensesUrl ?? null) as string | null,
    portalUpdatesUrl: (raw.portalUpdatesUrl ?? raw.PortalUpdatesUrl ?? null) as string | null,
    portalSupportUrl: (raw.portalSupportUrl ?? raw.PortalSupportUrl ?? null) as string | null,
    isDevelopmentHost: Boolean(raw.isDevelopmentHost ?? raw.IsDevelopmentHost ?? false),
    portalInstallationsUrl: (raw.portalInstallationsUrl ?? raw.PortalInstallationsUrl ?? null) as
      | string
      | null,
  };
}

export function normalizePackage(raw: Record<string, unknown>): HubPackageDto {
  return {
    id: String(raw.id ?? raw.Id ?? ""),
    name: String(raw.name ?? raw.Name ?? ""),
    description: String(raw.description ?? raw.Description ?? ""),
    version: String(raw.version ?? raw.Version ?? ""),
    icon: (raw.icon ?? raw.Icon ?? null) as string | null,
    documentationUrl: (raw.documentationUrl ?? raw.DocumentationUrl ?? null) as string | null,
    status: String(raw.status ?? raw.Status ?? "Active"),
    capabilities: (raw.capabilities ?? raw.Capabilities ?? []) as string[],
    licenseStatus: (raw.licenseStatus ?? raw.LicenseStatus ?? null) as string | null,
    licensePlan: (raw.licensePlan ?? raw.LicensePlan ?? null) as string | null,
    licenseSites: (raw.licenseSites ?? raw.LicenseSites ?? null) as number | null,
    manageSubscriptionUrl: (raw.manageSubscriptionUrl ?? raw.ManageSubscriptionUrl ?? null) as string | null,
    updateStatus: (raw.updateStatus ?? raw.UpdateStatus ?? null) as string | null,
    latestCompatibleVersion: (raw.latestCompatibleVersion ?? raw.LatestCompatibleVersion ?? null) as
      | string
      | null,
    updateReason: (raw.updateReason ?? raw.UpdateReason ?? null) as string | null,
    releaseNotesSummary: (raw.releaseNotesSummary ?? raw.ReleaseNotesSummary ?? null) as string | null,
    securityUpdateAvailable: Boolean(raw.securityUpdateAvailable ?? raw.SecurityUpdateAvailable ?? false),
    criticalUpdateAvailable: Boolean(raw.criticalUpdateAvailable ?? raw.CriticalUpdateAvailable ?? false),
    breakingChange: Boolean(raw.breakingChange ?? raw.BreakingChange ?? false),
    updateStatusAvailable: Boolean(
      raw.updateStatusAvailable ?? raw.UpdateStatusAvailable ?? true,
    ),
    updateLastCheckedUtc: (raw.updateLastCheckedUtc ?? raw.UpdateLastCheckedUtc ?? null) as string | null,
  };
}

/** "Share anonymous usage statistics" (see UmbfyUsageStatisticsService). */
export interface HubUsageStatisticsDto {
  allowed: boolean;
  connected: boolean;
  decided: boolean;
  enabled: boolean;
  canChange: boolean;
  lastSentUtc?: string | null;
  /** Exactly what is sent. */
  preview?: unknown;
}

export function fetchHubUsageStatistics(getConfig: HubAuthConfigProvider, signal?: AbortSignal): Promise<HubUsageStatisticsDto> {
  return hubFetch<HubUsageStatisticsDto>(getConfig, "usage-statistics", { signal });
}

export function saveHubUsageStatistics(getConfig: HubAuthConfigProvider, enabled: boolean): Promise<HubUsageStatisticsDto> {
  return hubFetch<HubUsageStatisticsDto>(getConfig, "usage-statistics", {
    method: "PUT",
    body: JSON.stringify({ enabled }),
  });
}

/** The dashboard asks once: allowed, not connected, not decided yet, and the user is an administrator. */
export function shouldAskForUsageStatistics(status: HubUsageStatisticsDto | undefined): boolean {
  return Boolean(status && status.allowed && status.canChange && !status.connected && !status.decided);
}
