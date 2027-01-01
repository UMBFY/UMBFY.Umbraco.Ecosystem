import { describeUpdateStatus, type HubPackageDto, type HubSummaryDto } from "./hub.api.js";

/** How loud an item on the dashboard is. */
export type HubTone = "positive" | "warning" | "danger" | "default";

/** One "Needs attention" entry. */
export interface HubAttentionItem {
  id: string;
  tone: Exclude<HubTone, "positive">;
  title: string;
  detail: string;
  /** The package it concerns (opens its details), if any. */
  packageId?: string;
  /** `connect` asks the dashboard to start "Connect UMBFY Account". */
  action?: "connect" | "details";
}

const LICENCE_PROBLEMS = /expired|suspended|revoked|cancel|unlicensed|invalid|grace/i;
const UPDATE_PROBLEMS = new Set(["Unsupported", "Incompatible"]);

/** The update line for one package, in words, with a tone. Never shows raw status codes or timestamps. */
export function packageUpdate(pkg: HubPackageDto): { label: string; tone: HubTone } {
  if (pkg.criticalUpdateAvailable) return { label: `Critical update ${pkg.latestCompatibleVersion ?? ""}`.trim(), tone: "danger" };
  if (pkg.securityUpdateAvailable) return { label: `Security update ${pkg.latestCompatibleVersion ?? ""}`.trim(), tone: "danger" };
  if (pkg.updateStatusAvailable === false || !pkg.updateStatus || pkg.updateStatus === "Unavailable") {
    return { label: "Not checked", tone: "default" };
  }
  if (pkg.updateStatus === "UpdateAvailable") {
    return { label: pkg.latestCompatibleVersion ? `Update to ${pkg.latestCompatibleVersion}` : "Update available", tone: "warning" };
  }
  if (pkg.updateStatus === "Current") return { label: "Up to date", tone: "positive" };
  if (UPDATE_PROBLEMS.has(pkg.updateStatus)) return { label: describeUpdateStatus(pkg.updateStatus), tone: "warning" };
  return { label: describeUpdateStatus(pkg.updateStatus), tone: "default" };
}

/** The status chip of a package. */
export function packageStatus(pkg: HubPackageDto): { label: string; tone: HubTone } {
  switch (pkg.status) {
    case "Active":
      return { label: "Active", tone: "positive" };
    case "Warning":
      return { label: "Warning", tone: "warning" };
    case "Error":
      return { label: "Error", tone: "danger" };
    case "Disabled":
      return { label: "Disabled", tone: "default" };
    default:
      return { label: String(pkg.status || "Unknown"), tone: "default" };
  }
}

/** The licence line: plan and state, or "Free" when the package has no licence. */
export function packageLicence(pkg: HubPackageDto): { label: string; tone: HubTone } {
  const status = pkg.licenseStatus?.trim();
  const plan = pkg.licensePlan?.trim();
  if (!status && !plan) return { label: "—", tone: "default" };
  if (status && LICENCE_PROBLEMS.test(status)) return { label: plan ? `${plan} · ${status}` : status, tone: "warning" };
  const sites = pkg.licenseSites ? `${pkg.licenseSites} ${pkg.licenseSites === 1 ? "site" : "sites"}` : "";
  return { label: [plan, status, sites].filter(Boolean).join(" · "), tone: "positive" };
}

/** The licence of one package, field by field, for the Licences page. */
export function packageLicenceDetails(pkg: HubPackageDto): { plan?: string; status?: string; sites?: number; manageUrl?: string; tone: HubTone } {
  const status = pkg.licenseStatus?.trim() || undefined;
  return {
    plan: pkg.licensePlan?.trim() || undefined,
    status,
    sites: pkg.licenseSites || undefined,
    manageUrl: pkg.manageSubscriptionUrl?.trim() || undefined,
    tone: !status ? "default" : LICENCE_PROBLEMS.test(status) ? "warning" : "positive",
  };
}

/** Everything that needs a person, most serious first. Empty when all is well. */
/** The account facts the attention list needs: the dashboard passes its summary, the header app its notifications. */
export type HubAttentionAccount = Pick<HubSummaryDto, "isConnected" | "isDevelopmentHost" | "canConnect">;

export function attentionItems(packages: HubPackageDto[], summary?: HubAttentionAccount): HubAttentionItem[] {
  const items: HubAttentionItem[] = [];
  for (const pkg of packages) {
    if (pkg.status === "Error") {
      items.push({ id: `${pkg.id}:error`, tone: "danger", title: `${pkg.name} reports an error`, detail: "Open its details for the health checks.", packageId: pkg.id, action: "details" });
    } else if (pkg.status === "Warning") {
      items.push({ id: `${pkg.id}:warning`, tone: "warning", title: `${pkg.name} needs attention`, detail: "Open its details for the health checks.", packageId: pkg.id, action: "details" });
    }

    if (pkg.criticalUpdateAvailable || pkg.securityUpdateAvailable) {
      items.push({
        id: `${pkg.id}:security`,
        tone: "danger",
        title: `${pkg.criticalUpdateAvailable ? "Critical" : "Security"} update for ${pkg.name}`,
        detail:
          (pkg.latestCompatibleVersion ? `Update ${pkg.version} → ${pkg.latestCompatibleVersion}.` : "Update as soon as possible.") +
          (pkg.breakingChange ? " It has breaking changes: manual steps are needed, see the release notes." : ""),
        packageId: pkg.id,
        action: "details",
      });
    } else if (pkg.updateStatus === "UpdateAvailable" && pkg.breakingChange) {
      // A breaking upgrade is not a click: someone has to change templates, configuration or code. Say so in the
      // title, so it is not read as one more routine update.
      const notes = (pkg.releaseNotesSummary ?? pkg.updateReason ?? "").trim();
      items.push({
        id: `${pkg.id}:manual`,
        tone: "warning",
        title: `${pkg.name}${pkg.latestCompatibleVersion ? ` ${pkg.latestCompatibleVersion}` : ""}: manual changes required`,
        detail: `${pkg.latestCompatibleVersion ? `${pkg.version} → ${pkg.latestCompatibleVersion} has` : "The next version has"} breaking changes. ${notes || "Read the release notes before you upgrade."}`,
        packageId: pkg.id,
        action: "details",
      });
    } else if (pkg.updateStatus === "UpdateAvailable") {
      items.push({
        id: `${pkg.id}:update`,
        tone: "warning",
        title: `Update available for ${pkg.name}`,
        detail: pkg.latestCompatibleVersion ? `${pkg.version} → ${pkg.latestCompatibleVersion}.` : "A newer version is available.",
        packageId: pkg.id,
        action: "details",
      });
    } else if (pkg.updateStatus && UPDATE_PROBLEMS.has(pkg.updateStatus)) {
      items.push({ id: `${pkg.id}:support`, tone: "warning", title: `${pkg.name}: ${describeUpdateStatus(pkg.updateStatus)}`, detail: pkg.updateReason ?? "Check the supported versions.", packageId: pkg.id, action: "details" });
    }

    if (pkg.licenseStatus && LICENCE_PROBLEMS.test(pkg.licenseStatus)) {
      items.push({ id: `${pkg.id}:licence`, tone: "warning", title: `${pkg.name} licence: ${pkg.licenseStatus}`, detail: "Paid features may be limited until the licence is renewed.", packageId: pkg.id, action: "details" });
    }
  }

  // Not on a development host: everything is enabled there and no licence applies, so it does not need attention.
  // The account card still offers the button there.
  if (summary && !summary.isConnected && !summary.isDevelopmentHost && summary.canConnect) {
    items.push({
      id: "account",
      tone: "default",
      title: "Connect your account",
      detail: "Connecting brings in your licences and update checks. Nothing is sent until you connect.",
      action: "connect",
    });
  }

  const order: Record<HubAttentionItem["tone"], number> = { danger: 0, warning: 1, default: 2 };
  // Among warnings, an upgrade that needs someone to change things comes before routine ones.
  const manual = (item: HubAttentionItem) => (item.id.endsWith(":manual") ? 0 : 1);
  return items.sort((a, b) => order[a.tone] - order[b.tone] || manual(a) - manual(b));
}

/** The three headline tiles. */
export function dashboardTiles(packages: HubPackageDto[], summary?: HubSummaryDto): Array<{ id: string; label: string; value: string; detail: string; tone: HubTone }> {
  const unhealthy = packages.filter((p) => p.status === "Error" || p.status === "Warning").length;
  const checked = packages.filter((p) => p.updateStatusAvailable !== false && p.updateStatus && p.updateStatus !== "Unavailable");
  const updates = packages.filter((p) => p.updateStatus === "UpdateAvailable" || p.securityUpdateAvailable || p.criticalUpdateAvailable).length;
  return [
    {
      id: "packages",
      label: "Packages",
      value: String(packages.length),
      detail: unhealthy === 0 ? "All healthy" : `${unhealthy} need${unhealthy === 1 ? "s" : ""} attention`,
      tone: unhealthy === 0 ? "positive" : "warning",
    },
    {
      id: "updates",
      label: "Updates",
      value: checked.length === 0 ? "—" : String(updates),
      detail: checked.length === 0 ? "Checked once your account is connected" : updates === 0 ? "Everything up to date" : `${updates} available`,
      tone: checked.length === 0 ? "default" : updates === 0 ? "positive" : "warning",
    },
    {
      id: "account",
      label: "Account",
      value: summary?.isConnected ? "Connected" : "Not connected",
      detail: summary?.isConnected ? "Licences and updates sync automatically" : "Works offline; connect for licences and updates",
      tone: summary?.isConnected ? "positive" : "default",
    },
  ];
}

/** "Checked 5 minutes ago" / "Checked on 9 Nov 2026"; undefined when there is no valid date. */
export function formatChecked(utc: string | null | undefined, now: Date = new Date(), locale?: string): string | undefined {
  if (!utc) return undefined;
  const when = new Date(utc);
  if (Number.isNaN(when.getTime()) || when.getFullYear() < 2000) return undefined;
  const seconds = Math.round((when.getTime() - now.getTime()) / 1000);
  const abs = Math.abs(seconds);
  const rtf = new Intl.RelativeTimeFormat(locale, { numeric: "auto" });
  if (abs < 60) return "Checked just now";
  if (abs < 3600) return `Checked ${rtf.format(Math.round(seconds / 60), "minute")}`;
  if (abs < 86400) return `Checked ${rtf.format(Math.round(seconds / 3600), "hour")}`;
  if (abs < 7 * 86400) return `Checked ${rtf.format(Math.round(seconds / 86400), "day")}`;
  return `Checked on ${when.toLocaleDateString(locale, { day: "numeric", month: "short", year: "numeric" })}`;
}

/** Initials for packages without an icon ("Media Order" → "MO"). */
export function packageInitials(name: string): string {
  const words = name.replace(/^UMBFY\s+/i, "").split(/\s+/).filter(Boolean);
  const letters = words.length >= 2 ? words[0][0] + words[1][0] : (words[0] ?? "?").slice(0, 2);
  return letters.toUpperCase();
}

/**
 * A package's icon as an image path the Hub may load, or null to show its initials instead. Only a plain path on
 * this site is used (`/App_Plugins/...`): no other origin, no protocol-relative or scheme URL, no whitespace or
 * control characters, and an image extension.
 */
export function packageIconSrc(icon: string | null | undefined): string | null {
  const value = icon?.trim();
  if (!value || value.length > 512) return null;
  if (!value.startsWith("/") || value.startsWith("//") || value.startsWith("/\\")) return null;
  if (/[\s:\\]/.test(value) || hasControlCharacter(value)) return null;
  return /\.(svg|png|webp)(\?[\w.=&-]*)?$/i.test(value) ? value : null;
}

function hasControlCharacter(value: string): boolean {
  for (let i = 0; i < value.length; i++) {
    const code = value.charCodeAt(i);
    if (code < 0x20 || code === 0x7f) return true;
  }
  return false;
}

/** Packages in display order: problems first, then by name; the Hub itself last. */
export function sortPackages(packages: HubPackageDto[], hubId?: string): HubPackageDto[] {
  const rank = (p: HubPackageDto) => (p.id === hubId ? 3 : p.status === "Error" ? 0 : p.status === "Warning" ? 1 : 2);
  return [...packages].sort((a, b) => rank(a) - rank(b) || a.name.localeCompare(b.name));
}
