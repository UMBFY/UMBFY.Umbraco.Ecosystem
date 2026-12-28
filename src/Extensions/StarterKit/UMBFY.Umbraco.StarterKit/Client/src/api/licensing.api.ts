import { serverErrorMessage, starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

/** 0.99: a licensable feature (block, module, look or starter kit). */
export interface LicenceFeature {
  key: string;
  name: string;
  group: string;
  description: string;
  core: boolean;
  on: boolean;
}

export interface InstalledLicence {
  id: string;
  source: string;
  valid: boolean;
  error?: string | null;
  inGrace: boolean;
  customer?: string | null;
  plan?: string | null;
  domains: string[];
  nonProductionHosts: string[];
  expiresUtc?: string | null;
  featureCount: number;
  coversThisHost: boolean;
  activatedBy?: string | null;
  activatedUtc?: string | null;
}

export type LicenceMode = "Free" | "Production" | "NonProduction" | "Grace" | "Development";

/** The installation's UMBFY portal subscription, read through the UMBFY Hub. */
export interface PortalSubscription {
  plan?: string | null;
  state: string;
  usable: boolean;
  allFeatures: boolean;
  featureCount: number;
  validUntil?: string | null;
  reason?: string | null;
  manageSubscriptionUrl?: string | null;
  /** The plan's lifetime totals for this website (a free plan's limits); empty when nothing is limited. */
  limits?: PlanLimit[];
}

/** One limit of the plan, e.g. "New websites: 1 of 1 used". `used` is null when the portal could not be asked. */
export interface PlanLimit {
  key: string;
  name: string;
  limit: number;
  used?: number | null;
  remaining?: number | null;
}

/** "1 of 1 used", or "up to 10" when the portal could not say what is used. */
export function describeLimit(limit: PlanLimit): string {
  return limit.used === null || limit.used === undefined
    ? `up to ${limit.limit}`
    : `${limit.used} of ${limit.limit} used`;
}

/** Where a host's plan comes from. */
export type LicenceSource = "Key" | "Subscription" | "Development" | "None";

export interface LicensingStatus {
  host: string;
  mode: LicenceMode;
  source?: LicenceSource;
  plan?: string | null;
  customer?: string | null;
  expiresUtc?: string | null;
  features: LicenceFeature[];
  licences: InstalledLicence[];
  isIssuer: boolean;
  subscription?: PortalSubscription | null;
}

export interface LicencePlan {
  id: string;
  name: string;
  description?: string | null;
  features: string[];
  updatedUtc: string;
}

export interface IssuedLicence {
  licenceId: string;
  customer?: string | null;
  plan: string;
  features: string[];
  domains: string[];
  nonProductionHosts: string[];
  issuedUtc: string;
  expiresUtc: string;
  key: string;
  issuedBy?: string | null;
}

export interface KitRequirement {
  key: string;
  name: string;
  requires: string[];
}

export interface IssuerData {
  configured: boolean;
  problem?: string | null;
  features: LicenceFeature[];
  kits: KitRequirement[];
  plans: LicencePlan[];
  issued: IssuedLicence[];
}

export interface IssueLicenceRequest {
  planId: string;
  customer?: string;
  domains: string[];
  nonProductionHosts: string[];
  expiresUtc: string;
}

const PATH = "licensing";

export const fetchLicensingStatus = (getConfig: StarterKitAuthConfigProvider) => starterKitFetch<LicensingStatus>(getConfig, PATH);

/** Adds a licence key; resolves to the server's message, or throws with it. */
export async function activateLicence(getConfig: StarterKitAuthConfigProvider, key: string): Promise<string> {
  try {
    const result = await starterKitFetch<{ success: boolean; message: string }>(getConfig, PATH, {
      method: "POST",
      body: JSON.stringify({ key }),
    });
    return result.message;
  } catch (error) {
    const body = (error as { body?: { message?: string } }).body;
    throw new Error(body?.message ?? "The licence could not be added.");
  }
}

/** Reads the UMBFY portal subscription now (through the UMBFY Hub) and returns the updated status. */
export async function refreshSubscription(getConfig: StarterKitAuthConfigProvider): Promise<LicensingStatus> {
  try {
    return await starterKitFetch<LicensingStatus>(getConfig, `${PATH}/subscription/refresh`, { method: "POST" });
  } catch (error) {
    throw new Error(serverErrorMessage(error) ?? "The subscription could not be checked. Try again in a minute.");
  }
}

export const removeLicence = (getConfig: StarterKitAuthConfigProvider, id: string) =>
  starterKitFetch<void>(getConfig, `${PATH}/${encodeURIComponent(id)}`, { method: "DELETE" });

export const fetchIssuer = (getConfig: StarterKitAuthConfigProvider) => starterKitFetch<IssuerData>(getConfig, `${PATH}/issuer`);

export async function savePlan(
  getConfig: StarterKitAuthConfigProvider,
  plan: { id?: string; name: string; description?: string; features: string[] },
): Promise<LicencePlan> {
  try {
    return await starterKitFetch<LicencePlan>(getConfig, `${PATH}/issuer/plans`, { method: "POST", body: JSON.stringify(plan) });
  } catch (error) {
    throw new Error(serverErrorMessage(error) ?? "The plan could not be saved.");
  }
}

export const deletePlan = (getConfig: StarterKitAuthConfigProvider, id: string) =>
  starterKitFetch<void>(getConfig, `${PATH}/issuer/plans/${encodeURIComponent(id)}`, { method: "DELETE" });

export async function issueLicence(getConfig: StarterKitAuthConfigProvider, request: IssueLicenceRequest): Promise<IssuedLicence> {
  try {
    return await starterKitFetch<IssuedLicence>(getConfig, `${PATH}/issuer/licences`, { method: "POST", body: JSON.stringify(request) });
  } catch (error) {
    throw new Error(serverErrorMessage(error) ?? "The licence could not be issued.");
  }
}

/** The groups in catalogue order, each with its features. */
export function groupFeatures(features: LicenceFeature[]): Array<{ group: string; features: LicenceFeature[] }> {
  const groups: Array<{ group: string; features: LicenceFeature[] }> = [];
  for (const feature of features) {
    let entry = groups.find((g) => g.group === feature.group);
    if (!entry) {
      entry = { group: feature.group, features: [] };
      groups.push(entry);
    }
    entry.features.push(feature);
  }
  return groups;
}

/** A plan's selection plus everything the chosen starter kits need (so a kit never imports hidden blocks). */
export function withKitRequirements(selected: string[], kits: KitRequirement[]): string[] {
  const result = new Set(selected);
  for (const kit of kits) {
    if (result.has(kit.key)) kit.requires.forEach((k) => result.add(k));
  }
  return [...result];
}

/** Features a selected kit uses that the plan leaves out. */
export function missingForKits(selected: string[], kits: KitRequirement[]): Array<{ kit: string; missing: string[] }> {
  const chosen = new Set(selected);
  return kits
    .filter((k) => chosen.has(k.key))
    .map((k) => ({ kit: k.name, missing: k.requires.filter((r) => !chosen.has(r)) }))
    .filter((k) => k.missing.length > 0);
}

/** One line on what this backoffice host gets, and the colour of the notice. */
export function describeMode(status: Pick<LicensingStatus, "mode" | "plan" | "host"> & Partial<Pick<LicensingStatus, "subscription" | "source">>): {
  tone: "positive" | "warning" | "danger" | "default";
  text: string;
} {
  switch (status.mode) {
    case "Development":
      return {
        tone: "default",
        text: `${status.host} is a local development address: every feature is on here, and no licence is needed. On the live domain, the website gets the features of its plan.`,
      };
    case "Production":
      return { tone: "positive", text: `Licensed: ${status.plan ?? "plan"}${sourceNote(status.source)}.` };
    case "NonProduction":
      return { tone: "positive", text: `Licensed for staging and testing: ${status.plan ?? "plan"}${sourceNote(status.source)}.` };
    case "Grace":
      return {
        tone: "warning",
        text: `The licence (${status.plan ?? "plan"}) has expired and works only during its 14-day grace period. Renew it to keep its features.`,
      };
    default:
      if (status.subscription && !status.subscription.usable) {
        return {
          tone: "danger",
          text: "No licence: only the basics (sections, columns, text, images, hero, contact form) are shown on the website, because the UMBFY subscription cannot be used (see below). Add a licence key below, or check the subscription in the UMBFY portal.",
        };
      }
      return {
        tone: "danger",
        text: "No licence: only the basics (sections, columns, text, images, hero, contact form) are shown on the website. Add the licence key you received below, or connect this site to your UMBFY subscription with the UMBFY Hub.",
      };
  }
}

function sourceNote(source: LicenceSource | undefined): string {
  if (source === "Subscription") return ", from your UMBFY subscription";
  if (source === "Key") return ", from a licence key";
  return "";
}

/** A date input value (yyyy-mm-dd) one year from today. */
export function defaultExpiry(today = new Date()): string {
  const next = new Date(Date.UTC(today.getUTCFullYear() + 1, today.getUTCMonth(), today.getUTCDate()));
  return next.toISOString().slice(0, 10);
}
