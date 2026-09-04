import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import en from "../lang/en.js";

const root = resolve(import.meta.dirname, "..");

function readSrc(relativePath: string): string {
  return readFileSync(resolve(root, relativePath), "utf8");
}

describe("Content Health UI hardening", () => {
  const health = readSrc("components/content-guard-dashboard.element.ts");

  it("uses shared shell, header, alerts, filters, and relationship rows", () => {
    expect(health).toContain("umbfy-feature-shell");
    expect(health).toContain("umbfy-package-header");
    expect(health).toContain("umbfy-status-alert");
    expect(health).toContain("umbfy-summary-card");
    expect(health).toContain("umbfy-filter-bar");
    expect(health).toContain("umbfy-filter-select");
    expect(health).toContain("umbfy-relationship-row");
    expect(health).toContain("umbfy-empty-state");
    expect(health).toContain("contentGuard_health_resetFilters");
  });

  it("renders semantic alert states for healthy/issues/restricted/indeterminate", () => {
    expect(health).toContain('tone="positive"');
    expect(health).toContain("contentGuard_health_alertHealthyTitle");
    expect(health).toContain('tone="warning"');
    expect(health).toContain("contentGuard_health_alertIssuesTitle");
    expect(health).toContain("contentGuard_health_alertRestrictedTitle");
    expect(health).toContain("contentGuard_health_alertIndeterminateTitle");
    expect(health).toContain("contentGuard_health_emptyRestrictedTitle");
    expect(health).not.toMatch(/Everything is healthy/);
  });

  it("separates dependency index health from finding counts", () => {
    expect(health).toContain("contentGuard_health_indexTitle");
    expect(health).toContain("#renderIndexStatus");
    expect(health).not.toContain("<ul class=\"counts\">");
  });

  it("uses friendly finding labels instead of raw enum names in the UI", () => {
    expect(health).toContain("findingLabelKey");
    expect(health).toContain("contentGuard_health_findingTrashedTarget");
    expect(health).not.toMatch(/<span>\$\{item\.findingCode\}<\/span>/);
    expect(health).not.toContain("<option value=\"TrashedTarget\">TrashedTarget</option>");
  });

  it("keeps Open source/target authorization-gated and associated with rows", () => {
    expect(health).toContain("canNavigateSource");
    expect(health).toContain("canNavigateTarget");
    expect(health).toContain("contentGuard_health_openSource");
    expect(health).toContain("contentGuard_health_openTarget");
    expect(health).toContain("umbfy-action");
  });

  it("paginates with Previous / status / Next controls", () => {
    expect(health).toContain("contentGuard_whereUsed_previous");
    expect(health).toContain("contentGuard_whereUsed_next");
    expect(health).toContain("contentGuard_whereUsed_pageStatus");
    expect(health).toContain("class=\"pagination\"");
  });

  it("localizes all new Content Health UX strings", () => {
    for (const key of [
      "health_alertHealthyTitle",
      "health_alertIssuesTitle",
      "health_alertRestrictedTitle",
      "health_alertIndeterminateTitle",
      "health_indexTitle",
      "health_findingMissingTarget",
      "health_findingTrashedTarget",
      "health_resetFilters",
      "health_openTarget",
      "health_emptyHealthyTitle",
      "health_emptyRestrictedTitle",
      "health_helpTitle",
    ]) {
      expect(Object.keys(en.contentGuard)).toContain(key);
    }
  });
});
