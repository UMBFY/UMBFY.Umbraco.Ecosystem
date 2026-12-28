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
    expect(health).toContain("umbfy-health-metric");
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

  it("uses metric cards instead of a plain bullet summary list", () => {
    expect(health).toContain("umbfy-health-metric");
    expect(health).toContain("metric-grid");
    expect(health).toContain("contentGuard_health_visibleCount");
    expect(health).toContain("contentGuard_health_codeTrashed");
    expect(health).toContain("contentGuard_health_codeMissing");
    expect(health).toContain("contentGuard_health_codeUnpublished");
    expect(health).toContain("contentGuard_health_codeCultureIssues");
    expect(health).toContain('<section class="summary"');
    expect(health).not.toContain("<ul class=\"counts\">");
    expect(health).not.toContain("<ul class=\"summary\">");
    expect(health).not.toMatch(/Missing targets:/);
    // Metric cards are individual — not wrapped in one summary-card box.
    expect(health).not.toMatch(
      /umbfy-summary-card[^>]*>\s*<div class="metric-grid"/,
    );
  });

  it("hides definitive zero metrics for healthy and indeterminate states", () => {
    expect(health).toContain('response.status === "healthy" || response.status === "indeterminate"');
    expect(health).toContain("return nothing");
  });

  it("groups culture findings and separates dependency index status", () => {
    expect(health).toContain("contentGuard_health_codeCultureIssues");
    expect(health).toContain("targetCultureMissingCount");
    expect(health).toContain("culture-breakdown");
    expect(health).toContain("contentGuard_health_indexTitle");
    expect(health).toContain("#renderIndexCard");
  });

  it("renders dependency index recovery card and rebuild confirmation", () => {
    expect(health).toContain("contentGuard_health_indexRebuild");
    expect(health).toContain("contentGuard_health_indexRebuildConfirmTitle");
    expect(health).toContain("requestContentGuardIndexRebuild");
    expect(health).toContain("_confirmRebuild");
    expect(health).toContain("?disabled=${rebuilding}");
    expect(health).toContain("contentGuard_health_indexRelationships");
    expect(health).toContain("contentGuard_health_indexLastSuccess");
    expect(health).not.toMatch(/stack trace/i);
  });

  it("shows Rebuild Index whenever canRebuildIndex is true, including Healthy", () => {
    expect(health).toContain("response.canRebuildIndex");
    // Must not gate the button on unhealthy/stale alone — Healthy admins need recovery.
    expect(health).not.toMatch(
      /canRebuildIndex\s*&&\s*\(?\s*(?:attention|!isHealthy|indexStatus\s*!==\s*"healthy")/,
    );
    const rebuildGate = health.match(/\$\{response\.canRebuildIndex[\s\S]*?<\/uui-button>/);
    expect(rebuildGate?.[0]).toContain("contentGuard_health_indexRebuild");
    expect(rebuildGate?.[0]).not.toContain("indexStatus === \"unhealthy\"");
  });

  it("uses the Umbraco peek(color, options) notification signature with headline", () => {
    expect(health).toContain("peekContentGuardNotification");
    expect(health).toContain("contentGuard_notificationHeadline");
    expect(health).not.toMatch(/peek\?\.\(\{\s*type/);
    expect(health).not.toMatch(/peek\(\{\s*type:/);
  });

  it("shows rebuilding progress UI and avoids duplicate indeterminate empty copy", () => {
    expect(health).toContain("contentGuard_health_alertRebuildingTitle");
    expect(health).toContain("uui-progress-bar");
    expect(health).toContain("uui-loader-bar");
    expect(health).toContain("contentGuard_health_indexProgressOf");
    expect(health).toContain('response.indexStatus === "rebuilding"');
    // Empty indeterminate copy is suppressed while rebuilding/unhealthy.
    expect(health).toMatch(/indexStatus === "rebuilding"[\s\S]*return nothing/);
  });

  it("keeps filters in a dedicated toolbar card", () => {
    expect(health).toContain("contentGuard_health_filtersTitle");
    expect(health).toContain("umbfy-filter-bar");
  });

  it("uses friendly finding labels instead of raw enum names in the UI", () => {
    expect(health).toContain("findingLabelKey");
    expect(health).toContain("contentGuard_health_findingTrashedTarget");
    expect(health).not.toMatch(/<span>\$\{item\.findingCode\}<\/span>/);
    expect(health).not.toContain("<option value=\"TrashedTarget\">TrashedTarget</option>");
    expect(health).not.toMatch(/\$\{item\.findingCode\}/);
  });

  it("keeps Open source/target authorization-gated and associated with rows", () => {
    expect(health).toContain("canNavigateSource");
    expect(health).toContain("canNavigateTarget");
    expect(health).toContain("contentGuard_health_openSource");
    expect(health).toContain("contentGuard_health_openTarget");
    expect(health).toContain("umbfy-action");
  });

  it("paginates through the shared list pager rather than its own prev/next buttons", () => {
    expect(health).toContain("umbfy-list-pager");
    expect(health).toContain("@umbfy-page-change");
    expect(health).toContain("visibleTotal");
    // The hand-rolled pager and its duplicated Where Used keys are gone.
    expect(health).not.toContain("contentGuard_whereUsed_previous");
    expect(health).not.toContain("contentGuard_whereUsed_next");
    expect(health).not.toContain("contentGuard_whereUsed_pageStatus");
  });

  it("clamps a stale page when a filter shrinks the total", () => {
    expect(health).toContain("resolvePaging");
  });

  it("localizes all new Content Health UX strings", () => {
    for (const key of [
      "health_alertHealthyTitle",
      "health_alertIssuesTitle",
      "health_alertRestrictedTitle",
      "health_alertIndeterminateTitle",
      "health_indexTitle",
      "health_summaryTitle",
      "health_filtersTitle",
      "health_findingsTitle",
      "health_codeCultureIssues",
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
