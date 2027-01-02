import {
  starterKitFetch,
  serverErrorMessage,
  starterKitFetchRaw,
  type StarterKitAuthConfigProvider,
} from "./starter-kit.api.js";
import { STARTER_KIT_API_BASE_PATH } from "../constants.js";

export interface StarterSiteSummary {
  id: string;
  name: string;
  tagline: string;
  description: string;
  category: string;
  defaultThemeId: string;
  defaultSiteName: string;
  pageCount: number;
  pages: string[];
  features: string[];
  /** 0.99: not included in the plan. */
  locked?: boolean;
}

export interface StarterSiteTheme {
  id: string;
  name: string;
  description: string;
  primary: string;
  accent: string;
  surface: string;
  surfaceAlt: string;
  inverse: string;
  text: string;
  /** 0.99: not included in the plan. */
  locked?: boolean;
}

export interface StarterSiteCatalog {
  kits: StarterSiteSummary[];
  themes: StarterSiteTheme[];
  canCreate: boolean;
}

export interface StarterSiteImportResponse {
  success: boolean;
  /** Phase 2: whether the Component Showcase was added to the new website. */
  showcaseInstalled?: boolean;
  homeKey?: string | null;
  pagesCreated: number;
  mediaCreated: number;
  editorGroup?: string | null;
  warnings: string[];
  error?: string | null;
}

/** A website that can be cloned (SK-08.5). */
export interface ProvisionableSite {
  homeKey: string;
  name: string;
  domains: string[];
  settingsName?: string | null;
  pages: number;
}

export interface SiteCloneRequest {
  sourceHomeKey: string;
  siteName: string;
  hostnames: string[];
  primaryDomain?: string;
  stagingDomains: string[];
  createEditorGroup: boolean;
}

export interface SiteCloneResponse {
  success: boolean;
  homeKey?: string | null;
  settingsKey?: string | null;
  pagesCopied: number;
  settingsNodesCopied: number;
  editorGroup?: string | null;
  warnings: string[];
  error?: string | null;
}

export interface FormSubmission {
  key: string;
  createdUtc: string;
  formName: string;
  name: string;
  email: string;
  phone?: string | null;
  company?: string | null;
  subject?: string | null;
  message: string;
  consent: boolean;
  deliveryStatus: string;
}

export interface FormSubmissionList {
  total: number;
  items: FormSubmission[];
}

export const fetchStarterSites = (getConfig: StarterKitAuthConfigProvider, signal?: AbortSignal) =>
  starterKitFetch<StarterSiteCatalog>(getConfig, "starter-sites", { signal });

/** Themed wireframe preview as a data: URL (rendered in an <img>, so SVG scripts can never run). */
export async function fetchStarterSitePreview(
  getConfig: StarterKitAuthConfigProvider,
  kitId: string,
  themeId: string,
  signal?: AbortSignal,
): Promise<string> {
  const response = await starterKitFetchRaw(
    getConfig,
    `starter-sites/${encodeURIComponent(kitId)}/preview?themeId=${encodeURIComponent(themeId)}`,
    { signal },
  );
  return "data:image/svg+xml;charset=utf-8," + encodeURIComponent(await response.text());
}

export async function createStarterSite(
  getConfig: StarterKitAuthConfigProvider,
  request: {
    kitId: string;
    themeId: string;
    siteName: string;
    hostname?: string;
    createEditorGroup?: boolean;
    includeComponentShowcase?: boolean;
  },
): Promise<StarterSiteImportResponse> {
  try {
    return await starterKitFetch<StarterSiteImportResponse>(getConfig, "starter-sites", {
      method: "POST",
      body: JSON.stringify(request),
    });
  } catch (error) {
    const status = (error as { status?: number }).status;
    return {
      success: false,
      pagesCreated: 0,
      mediaCreated: 0,
      warnings: [],
      error:
        status === 403
          ? "Only administrators can create websites."
          : (serverErrorMessage(error) ??
            (status === 400
              ? "The website could not be created. Check the site name and host name and try again."
              : "Something went wrong while creating the website. Please try again.")),
    };
  }
}

export const fetchSubmissions = (getConfig: StarterKitAuthConfigProvider, skip: number, take: number, signal?: AbortSignal) =>
  starterKitFetch<FormSubmissionList>(getConfig, `starter-sites/submissions?skip=${skip}&take=${take}`, { signal });

export const deleteSubmission = (getConfig: StarterKitAuthConfigProvider, key: string) =>
  starterKitFetchRaw(getConfig, `starter-sites/submissions/${encodeURIComponent(key)}`, { method: "DELETE" });

export async function downloadSubmissionsCsv(getConfig: StarterKitAuthConfigProvider): Promise<void> {
  const response = await starterKitFetchRaw(getConfig, "starter-sites/submissions/export");
  const url = URL.createObjectURL(await response.blob());
  const a = document.createElement("a");
  a.href = url;
  a.download = "form-submissions.csv";
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export const fetchProvisionableSites = (getConfig: StarterKitAuthConfigProvider, signal?: AbortSignal) =>
  starterKitFetch<ProvisionableSite[]>(getConfig, "starter-sites/sites", { signal });

export async function cloneSite(getConfig: StarterKitAuthConfigProvider, request: SiteCloneRequest): Promise<SiteCloneResponse> {
  try {
    return await starterKitFetch<SiteCloneResponse>(getConfig, "starter-sites/sites/clone", {
      method: "POST",
      body: JSON.stringify(request),
    });
  } catch (error) {
    const status = (error as { status?: number }).status;
    return {
      success: false,
      pagesCopied: 0,
      settingsNodesCopied: 0,
      warnings: [],
      error:
        status === 403
          ? "Only administrators can copy websites."
          : (serverErrorMessage(error) ?? "The website could not be copied. Please try again."),
    };
  }
}

/** One value per line or comma: "a.com, b.com" → ["a.com", "b.com"]. */
export const splitList = (value: string): string[] =>
  value
    .split(/[\s,;]+/)
    .map((v) => v.trim())
    .filter(Boolean);

/** SK-10: whether this installation's schema and Global Configuration match the installed package. */
export interface SchemaUpgradeRun {
  at: string;
  success: boolean;
  stamp: string;
  changes: number;
  notes: string[];
}

export interface SchemaUpgradeStatus {
  packageVersion: string;
  expectedStamp: string;
  storedStamp?: string | null;
  upToDate: boolean;
  websiteSettingsComplete: boolean;
  configurationFoldersComplete: boolean;
  /** SK-08.10: headers and footers moved from the settings into Header and Footer nodes. */
  headerFooterNodesComplete?: boolean;
  /** SK-08.11: Global Defaults taken over by every website and removed. */
  globalDefaultsRemoved?: boolean;
  autoInstall: boolean;
  serverRole: string;
  canRunHere: boolean;
  lastRun?: SchemaUpgradeRun | null;
}

export const fetchSchemaStatus = (getConfig: StarterKitAuthConfigProvider, signal?: AbortSignal) =>
  starterKitFetch<SchemaUpgradeStatus>(getConfig, "starter-sites/schema-status", { signal });

export async function runSchemaUpgrade(getConfig: StarterKitAuthConfigProvider): Promise<SchemaUpgradeRun> {
  try {
    return await starterKitFetch<SchemaUpgradeRun>(getConfig, "starter-sites/schema-status/upgrade", { method: "POST" });
  } catch (error) {
    const status = (error as { status?: number }).status;
    const body = (error as { body?: unknown }).body as Partial<SchemaUpgradeRun> | undefined;
    if (body && Array.isArray(body.notes)) return { at: "", stamp: "", changes: 0, ...body, success: false } as SchemaUpgradeRun;
    return {
      at: new Date().toISOString(),
      success: false,
      stamp: "",
      changes: 0,
      notes: [status === 403 ? "Only administrators can run the upgrade." : (serverErrorMessage(error) ?? "The upgrade could not be started. Please try again.")],
    };
  }
}

export type SchemaHealth = { tone: "positive" | "warning" | "danger"; headline: string; advice: string[] };

/** Turns the status into one plain-language verdict and what to do about it. */
export function describeSchemaStatus(s: SchemaUpgradeStatus): SchemaHealth {
  const advice: string[] = [];
  if (!s.autoInstall) advice.push("Automatic upgrades are switched off (UMBFY:StarterKit:AutoInstallComponentSchema = false). Run the upgrade below after each package update.");
  if (!s.canRunHere) advice.push(`This server is a load-balanced front-end (${s.serverRole}). Upgrades run on the scheduling server only; open the backoffice there.`);
  if (s.lastRun && !s.lastRun.success) advice.push("The last upgrade did not finish. Its notes are below; run it again after fixing the cause.");
  const nodes = s.headerFooterNodesComplete !== false && s.globalDefaultsRemoved !== false;
  const complete = s.upToDate && s.websiteSettingsComplete && s.configurationFoldersComplete && nodes;
  if (complete && (!s.lastRun || s.lastRun.success)) {
    return { tone: "positive", headline: `Up to date: the content structure matches package ${s.packageVersion}.`, advice };
  }
  if (!s.upToDate) advice.unshift(`The content structure is from an earlier version (${s.storedStamp ?? "not installed"}); this package expects ${s.expectedStamp}.`);
  if (s.upToDate && s.headerFooterNodesComplete === false) advice.unshift("Some websites' headers and footers have not been moved into Header and Footer nodes yet. The notes below say why.");
  if (s.upToDate && s.globalDefaultsRemoved === false) advice.unshift("Global Defaults has not been removed yet: some websites still take values from it. The notes below say why.");
  if (s.upToDate && !s.configurationFoldersComplete) advice.unshift("Menus, headers, footers or themes have not all been moved into their Navigation and Designs folders yet.");
  if (s.upToDate && !s.websiteSettingsComplete) advice.unshift("Some websites have not been moved to Global Configuration yet (their Home page has unpublished changes).");
  return { tone: s.lastRun && !s.lastRun.success ? "danger" : "warning", headline: "The content structure needs an upgrade.", advice };
}

/** Phase 2: the Component Showcase — one demonstration page per component, in the website's own theme. */
export interface ShowcaseStatus {
  installed: boolean;
  pages: number;
  missingPages: number;
  version?: string | null;
  /** Pages an earlier generator made: their content is the customer's, so they are never rewritten. */
  outdatedPages?: number;
  /** The showcase's own index page. */
  rootKey?: string | null;
}

/** What Content Guard's Safe Delete says about deleting one page. Null: not installed, off, or nothing to confirm. */
export interface DeleteImpact {
  blocked: boolean;
  /** Links to the page from other content, as far as this user may see them. */
  links: number;
  fingerprint: string;
}

const SAFE_DELETE_PATH = `${STARTER_KIT_API_BASE_PATH.replace(/starter-kit$/, "content-guard")}/safe-delete`;

async function safeDelete(getConfig: StarterKitAuthConfigProvider, action: string, body: unknown): Promise<Response> {
  const config = await getConfig();
  const token = typeof config.token === "function" ? await config.token() : config.token;
  return fetch(`${config.base ?? ""}${SAFE_DELETE_PATH}/${action}`, {
    method: "POST",
    credentials: config.credentials ?? "include",
    headers: { Authorization: `Bearer ${token}`, "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

/** Asks Content Guard, when it is installed, what depends on a page that is about to be deleted. */
export async function fetchDeleteImpact(getConfig: StarterKitAuthConfigProvider, targetKey: string): Promise<DeleteImpact | null> {
  try {
    const response = await safeDelete(getConfig, "evaluate", { targets: [{ targetKey, targetKind: "content" }] });
    if (!response.ok) return null;
    const result = (await response.json()) as {
      anyBlocked: boolean;
      anyRequiresConfirmation: boolean;
      targets: { fingerprint: string; visibleDependencyTotal: number }[];
    };
    const target = result.targets?.[0];
    if (!target || (!result.anyBlocked && !result.anyRequiresConfirmation)) return null;
    return { blocked: result.anyBlocked, links: target.visibleDependencyTotal, fingerprint: target.fingerprint };
  } catch {
    return null;
  }
}

/** Tells Content Guard the person has seen the impact and chose to delete. False when it changed in the meantime. */
export async function confirmDelete(getConfig: StarterKitAuthConfigProvider, targetKey: string, fingerprint: string): Promise<boolean> {
  try {
    return (await safeDelete(getConfig, "confirm", { targetKey, targetKind: "content", fingerprint })).ok;
  } catch {
    return false;
  }
}

export interface ShowcaseInstallResult {
  success: boolean;
  rootKey?: string | null;
  pagesCreated: number;
  mediaCreated: number;
  warnings: string[];
  error?: string | null;
  /** Pages published by this install, and pages created but left unpublished (installing again retries them). */
  pagesPublished?: number;
  pagesIncomplete?: number;
}

export interface ShowcaseRemovalResult {
  success: boolean;
  pagesRemoved: number;
  error?: string | null;
  /** Kept because the customer's own content sits underneath them, or still used elsewhere on the site. */
  pagesKept?: number;
  mediaKept?: number;
  warnings?: string[];
}

export const fetchShowcaseStatus = (getConfig: StarterKitAuthConfigProvider, homeKey: string, signal?: AbortSignal) =>
  starterKitFetch<ShowcaseStatus>(getConfig, `starter-sites/${encodeURIComponent(homeKey)}/showcase`, { signal });

export async function installShowcase(
  getConfig: StarterKitAuthConfigProvider,
  homeKey: string,
): Promise<ShowcaseInstallResult> {
  try {
    return await starterKitFetch<ShowcaseInstallResult>(getConfig, `starter-sites/${encodeURIComponent(homeKey)}/showcase`, {
      method: "POST",
    });
  } catch (error) {
    const status = (error as { status?: number }).status;
    return {
      success: false,
      pagesCreated: 0,
      mediaCreated: 0,
      warnings: [],
      error:
        status === 403
          ? "Only administrators can install the Component Showcase."
          : (serverErrorMessage(error) ?? "The Component Showcase could not be installed. Please try again."),
    };
  }
}

export async function removeShowcase(
  getConfig: StarterKitAuthConfigProvider,
  homeKey: string,
): Promise<ShowcaseRemovalResult> {
  try {
    return await starterKitFetch<ShowcaseRemovalResult>(getConfig, `starter-sites/${encodeURIComponent(homeKey)}/showcase`, {
      method: "DELETE",
    });
  } catch (error) {
    const status = (error as { status?: number }).status;
    return {
      success: false,
      pagesRemoved: 0,
      error:
        status === 403
          ? "Only administrators can remove the Component Showcase."
          : (serverErrorMessage(error) ?? "The Component Showcase could not be removed. Please try again."),
    };
  }
}
