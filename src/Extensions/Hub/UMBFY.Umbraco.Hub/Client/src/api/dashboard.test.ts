import { describe, expect, it } from "vitest";
import {
  attentionItems,
  packageIconSrc,
  dashboardTiles,
  formatChecked,
  packageInitials,
  packageLicence,
  packageLicenceDetails,
  packageStatus,
  packageUpdate,
  sortPackages,
} from "./dashboard.js";
import type { HubPackageDto, HubSummaryDto } from "./hub.api.js";

const pkg = (over: Partial<HubPackageDto> = {}): HubPackageDto => ({
  id: "UMBFY.Umbraco.Sample",
  name: "Sample",
  description: "",
  version: "1.0.0",
  status: "Active",
  capabilities: [],
  ...over,
});

const summary = (over: Partial<HubSummaryDto> = {}): HubSummaryDto => ({
  hubVersion: "1.0.0",
  installedPackageCount: 1,
  activePackageCount: 1,
  warningPackageCount: 0,
  errorPackageCount: 0,
  disabledPackageCount: 0,
  ...over,
});

describe("packageUpdate", () => {
  it("never shows raw codes and says 'Not checked' when the portal did not answer", () => {
    expect(packageUpdate(pkg({ updateStatusAvailable: false, updateLastCheckedUtc: "2026-11-09T15:15:19.2827616+00:00" }))).toEqual({ label: "Not checked", tone: "default" });
    expect(packageUpdate(pkg())).toEqual({ label: "Not checked", tone: "default" });
  });

  it("puts security above everything and names the version", () => {
    expect(packageUpdate(pkg({ updateStatus: "Current", securityUpdateAvailable: true, latestCompatibleVersion: "1.0.3" }))).toEqual({ label: "Security update 1.0.3", tone: "danger" });
  });

  it("describes available, current and unsupported", () => {
    expect(packageUpdate(pkg({ updateStatus: "UpdateAvailable", latestCompatibleVersion: "1.2.0" }))).toEqual({ label: "Update to 1.2.0", tone: "warning" });
    expect(packageUpdate(pkg({ updateStatus: "Current" }))).toEqual({ label: "Up to date", tone: "positive" });
    expect(packageUpdate(pkg({ updateStatus: "Incompatible" })).tone).toBe("warning");
  });
});

describe("packageStatus and packageLicence", () => {
  it("maps statuses to tones", () => {
    expect(packageStatus(pkg({ status: "Error" })).tone).toBe("danger");
    expect(packageStatus(pkg({ status: "Warning" })).tone).toBe("warning");
    expect(packageStatus(pkg()).tone).toBe("positive");
  });

  it("shows a dash for free packages and warns on expired licences", () => {
    expect(packageLicence(pkg()).label).toBe("—");
    expect(packageLicence(pkg({ licensePlan: "Pro", licenseStatus: "Active" }))).toEqual({ label: "Pro · Active", tone: "positive" });
    expect(packageLicence(pkg({ licensePlan: "Agency", licenseStatus: "Active", licenseSites: 8 })).label).toBe("Agency · Active · 8 sites");
    expect(packageLicence(pkg({ licensePlan: "Pro", licenseStatus: "Expired" })).tone).toBe("warning");
  });
});

describe("attentionItems", () => {
  it("is empty when everything is fine and the account is connected", () => {
    expect(attentionItems([pkg({ updateStatus: "Current" })], summary({ isConnected: true, portalBaseUrl: "https://p" }))).toEqual([]);
  });

  it("lists errors first, then updates and licences, then the account", () => {
    const items = attentionItems(
      [
        pkg({ id: "a", name: "A", updateStatus: "UpdateAvailable", latestCompatibleVersion: "1.1.0" }),
        pkg({ id: "b", name: "B", status: "Error" }),
        pkg({ id: "c", name: "C", licenseStatus: "Expired" }),
      ],
      summary({ isConnected: false, canConnect: true }),
    );
    expect(items.map((i) => i.id)).toEqual(["b:error", "a:update", "c:licence", "account"]);
    expect(items[0].tone).toBe("danger");
    expect(items.at(-1)?.action).toBe("connect");
  });

  it("does not ask to connect on a development host", () => {
    // Everything is already enabled on localhost and no licence applies, so connecting there would
    // spend a site of the allowance on a machine that never needed one.
    const items = attentionItems(
      [pkg()],
      summary({ isConnected: false, canConnect: true, isDevelopmentHost: true }),
    );

    expect(items.some((i) => i.action === "connect")).toBe(false);
  });

  it("still asks to connect on a live host", () => {
    const items = attentionItems(
      [pkg()],
      summary({ isConnected: false, canConnect: true, isDevelopmentHost: false }),
    );

    expect(items.some((i) => i.action === "connect")).toBe(true);
  });

  it("does not ask someone who cannot connect the site", () => {
    expect(attentionItems([pkg()], summary({ isConnected: false, canConnect: false }))).toEqual([]);
  });

  it("says a breaking upgrade needs manual changes", () => {
    const [item] = attentionItems([pkg({ updateStatus: "UpdateAvailable", latestCompatibleVersion: "2.0.0", breakingChange: true })], summary({ isConnected: true }));
    expect(item.detail).toContain("breaking");
    expect(item.id).toBe("UMBFY.Umbraco.Sample:manual");
    expect(item.title).toContain("manual changes required");
  });

  it("lists an upgrade that needs manual changes before routine warnings", () => {
    const items = attentionItems(
      [
        pkg({ id: "a", name: "A", updateStatus: "UpdateAvailable", latestCompatibleVersion: "1.1.0" }),
        pkg({ id: "b", name: "B", licenseStatus: "Expired" }),
        pkg({ id: "c", name: "C", updateStatus: "UpdateAvailable", latestCompatibleVersion: "2.0.0", breakingChange: true }),
      ],
      summary({ isConnected: true }),
    );
    expect(items.map((i) => i.id)).toEqual(["c:manual", "a:update", "b:licence"]);
  });

  it("puts the release notes of a breaking upgrade in its detail", () => {
    const [item] = attentionItems(
      [pkg({ updateStatus: "UpdateAvailable", latestCompatibleVersion: "2.0.0", breakingChange: true, releaseNotesSummary: "Move your partial views to Views/Partials/UMBFY." })],
      summary({ isConnected: true }),
    );
    expect(item.detail).toContain("Move your partial views");
  });

  it("keeps a security update first and still warns that it needs manual steps", () => {
    const [item] = attentionItems(
      [pkg({ updateStatus: "UpdateAvailable", latestCompatibleVersion: "2.0.0", securityUpdateAvailable: true, breakingChange: true })],
      summary({ isConnected: true }),
    );
    expect(item.tone).toBe("danger");
    expect(item.detail).toContain("manual steps");
  });
});

describe("dashboardTiles", () => {
  it("summarises health, updates and account", () => {
    const tiles = dashboardTiles([pkg(), pkg({ id: "b", status: "Warning" })], summary());
    expect(tiles.map((t) => t.id)).toEqual(["packages", "updates", "account"]);
    expect(tiles[0]).toMatchObject({ value: "2", detail: "1 needs attention", tone: "warning" });
    expect(tiles[1]).toMatchObject({ value: "—", tone: "default" });
    expect(tiles[2]).toMatchObject({ value: "Not connected" });
  });

  it("counts updates once checked", () => {
    const tiles = dashboardTiles([pkg({ updateStatus: "Current" }), pkg({ id: "b", updateStatus: "UpdateAvailable" })], summary({ isConnected: true }));
    expect(tiles[1]).toMatchObject({ value: "1", detail: "1 available", tone: "warning" });
    expect(tiles[2]).toMatchObject({ value: "Connected", tone: "positive" });
  });
});

describe("formatChecked", () => {
  const now = new Date("2026-11-09T15:20:00Z");
  it("is relative for recent checks and a date for old ones", () => {
    expect(formatChecked("2026-11-09T15:15:19.2827616+00:00", now, "en")).toBe("Checked 5 minutes ago");
    expect(formatChecked("2026-11-09T15:19:50Z", now, "en")).toBe("Checked just now");
    expect(formatChecked("2026-10-01T10:00:00Z", now, "en")).toMatch(/^Checked on /);
  });

  it("ignores missing, invalid and default dates", () => {
    expect(formatChecked(null, now)).toBeUndefined();
    expect(formatChecked("not a date", now)).toBeUndefined();
    expect(formatChecked("0001-01-01T00:00:00Z", now)).toBeUndefined();
  });
});

describe("packageInitials and sortPackages", () => {
  it("makes initials", () => {
    expect(packageInitials("Media Order")).toBe("MO");
    expect(packageInitials("UMBFY Hub")).toBe("HU");
    expect(packageInitials("Collaboration")).toBe("CO");
  });

  it("puts problems first and the Hub last", () => {
    const sorted = sortPackages(
      [pkg({ id: "hub", name: "UMBFY Hub" }), pkg({ id: "z", name: "Zeta" }), pkg({ id: "a", name: "Alpha" }), pkg({ id: "e", name: "Err", status: "Error" })],
      "hub",
    );
    expect(sorted.map((p) => p.id)).toEqual(["e", "a", "z", "hub"]);
  });
});

import { shouldAskForUsageStatistics } from "./hub.api.js";

describe("usage statistics prompt", () => {
  const base = { allowed: true, connected: false, decided: false, enabled: false, canChange: true };
  it("asks administrators once, on sites that are not connected", () => {
    expect(shouldAskForUsageStatistics(base)).toBe(true);
    expect(shouldAskForUsageStatistics({ ...base, decided: true })).toBe(false);
    expect(shouldAskForUsageStatistics({ ...base, connected: true })).toBe(false);
    expect(shouldAskForUsageStatistics({ ...base, canChange: false })).toBe(false);
    expect(shouldAskForUsageStatistics({ ...base, allowed: false })).toBe(false);
    expect(shouldAskForUsageStatistics(undefined)).toBe(false);
  });
});

describe("packageLicenceDetails", () => {
  const pkg = (over: Partial<HubPackageDto>): HubPackageDto => ({ id: "x", name: "X", description: "", version: "1.0.0", status: "Active", capabilities: [], ...over });

  it("keeps plan, status and sites apart and flags a licence problem", () => {
    expect(packageLicenceDetails(pkg({ licensePlan: "Agency", licenseStatus: "Active", licenseSites: 5 }))).toMatchObject({ plan: "Agency", status: "Active", sites: 5, tone: "positive" });
    expect(packageLicenceDetails(pkg({ licensePlan: "Agency", licenseStatus: "Expired" })).tone).toBe("warning");
    expect(packageLicenceDetails(pkg({}))).toEqual({ plan: undefined, status: undefined, sites: undefined, manageUrl: undefined, tone: "default" });
  });
});

describe("packageIconSrc", () => {
  it("accepts a plain image path on this site", () => {
    expect(packageIconSrc("/App_Plugins/UMBFY.StarterKit/assets/package-icon.svg")).toBe(
      "/App_Plugins/UMBFY.StarterKit/assets/package-icon.svg",
    );
    expect(packageIconSrc(" /App_Plugins/UMBFY.Hub/assets/icon.png?v=2 ")).toBe("/App_Plugins/UMBFY.Hub/assets/icon.png?v=2");
  });

  it.each([
    null,
    undefined,
    "",
    "   ",
    "icon-document",
    "App_Plugins/x/icon.svg",
    "//evil.example/icon.svg",
    "/\\evil.example/icon.svg",
    "https://evil.example/icon.svg",
    "/App_Plugins/x/javascript:alert(1).svg",
    "/App_Plugins/x/icon.svg\nx",
    "/App_Plugins/x/ic\u0001on.svg",
    "/App_Plugins/x/ic\u007fon.svg",
    "/App_Plugins/x/icon.js",
    "/App_Plugins/x/icon.html",
    `/${"a".repeat(600)}.svg`,
  ])("falls back to initials for %j", (icon) => {
    expect(packageIconSrc(icon)).toBeNull();
  });
});
