import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";
import {
  CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
  CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_APPLY_PATH,
  CONTENT_STUDIO_AI_CONNECTIONS_PATH,
  CONTENT_STUDIO_AI_CONSENT_PATH,
  CONTENT_STUDIO_AI_JOBS_PATH,
  CONTENT_STUDIO_AI_PROPOSALS_PATH,
  CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_AI_WORKSPACE_PATH,
  CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILES_PATH,
  CONTENT_STUDIO_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_HEALTH_PATH,
  CONTENT_STUDIO_HEALTH_SUMMARY_PATH,
  CONTENT_STUDIO_LOCALIZATION_ALIAS,
  CONTENT_STUDIO_MAPPINGS_PATH,
  CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
  CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
} from "./constants.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");

describe("Content Studio manifests", () => {
  it("bundle registers localization, dashboards, workspace views and AI modals", () => {
    expect(bundleManifests.map((m) => m.alias).sort()).toEqual(
      [
        CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
        CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
        CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
        CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
        CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS,
        CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
        CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
        CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
        CONTENT_STUDIO_DASHBOARD_ALIAS,
        CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
        CONTENT_STUDIO_LOCALIZATION_ALIAS,
        CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
        CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
      ].sort(),
    );
  });

  it("uses the package alias prefix for every extension", () => {
    for (const manifest of bundleManifests) {
      expect(manifest.alias.startsWith("Umbfy.ContentStudio.")).toBe(true);
    }
  });

  it("shows the dashboard in the Content section only", () => {
    const dashboard = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_DASHBOARD_ALIAS);
    expect(dashboard?.type).toBe("dashboard");
    expect(dashboard?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(dashboard?.meta).toMatchObject({ pathname: "content-studio", label: "#contentStudio_dashboardLabel" });
  });

  it("shows semantic mappings in the Settings section only", () => {
    const dashboard = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS);
    expect(dashboard?.type).toBe("dashboard");
    expect(dashboard?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Settings" }]);
    expect(dashboard?.meta).toMatchObject({
      pathname: "content-studio-mappings",
      label: "#contentStudio_mappingsDashboardLabel",
    });
  });

  it("binds the Health & SEO workspace view to the document workspace only", () => {
    const view = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS);
    expect(view?.type).toBe("workspaceView");
    expect(view?.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceAlias", match: "Umb.Workspace.Document" }]);
    expect(view?.meta).toMatchObject({
      pathname: "content-studio-health",
      label: "#contentStudio_healthWorkspaceTitle",
    });
  });

  it("binds the AI Studio workspace view to the document workspace only", () => {
    const view = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS);
    expect(view?.type).toBe("workspaceView");
    expect(view?.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceAlias", match: "Umb.Workspace.Document" }]);
    expect(view?.meta).toMatchObject({
      pathname: "content-studio-ai-studio",
      label: "#contentStudio_aiStudioTitle",
    });
  });

  it("dashboard element declares default and element exports for the extension loader", () => {
    const source = readFileSync(join(root, "src/components/content-studio-dashboard.element.ts"), "utf8");
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
  });

  it("settings mappings element declares default and element exports for the extension loader", () => {
    const source = readFileSync(join(root, "src/components/content-studio-mappings-settings.element.ts"), "utf8");
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
  });

  it("workspace element declares default and element exports for the extension loader", () => {
    const source = readFileSync(join(root, "src/components/content-studio-workspace.element.ts"), "utf8");
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
    expect(source).toContain("UMB_ENTITY_WORKSPACE_CONTEXT");
  });

  it("AI Studio element declares default and element exports for the extension loader", () => {
    const source = readFileSync(join(root, "src/components/content-studio-ai-studio.element.ts"), "utf8");
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
    expect(source).toContain("UMB_ENTITY_WORKSPACE_CONTEXT");
  });

  it("proposal review modal exposes a real Apply to draft control", () => {
    const source = readFileSync(join(root, "src/modals/proposal-review.modal.element.ts"), "utf8");
    expect(source).toContain("contentStudio_applyToDraft");
    expect(source).toContain("applyProposal");
    expect(source).not.toContain("proposalNoApply");
  });

  it("health routes are read-only GET paths under the Content Studio API", () => {
    expect(CONTENT_STUDIO_HEALTH_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/health");
    expect(CONTENT_STUDIO_HEALTH_SUMMARY_PATH).toBe(`${CONTENT_STUDIO_HEALTH_PATH}/summary`);
  });

  it("mappings routes sit under the Content Studio API root", () => {
    expect(CONTENT_STUDIO_MAPPINGS_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/mappings");
  });

  it("AI connection and consent routes sit under the Content Studio API root", () => {
    expect(CONTENT_STUDIO_AI_CONNECTIONS_PATH).toBe(
      "/umbraco/management/api/v1/umbfy/content-studio/ai/connections",
    );
    expect(CONTENT_STUDIO_AI_CONSENT_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/ai/consent");
  });

  it("jobs, proposals, apply and workspace routes sit under the Content Studio AI API root", () => {
    expect(CONTENT_STUDIO_AI_JOBS_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/ai/jobs");
    expect(CONTENT_STUDIO_AI_PROPOSALS_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/ai/proposals");
    expect(CONTENT_STUDIO_AI_APPLY_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/ai/apply");
    expect(CONTENT_STUDIO_AI_WORKSPACE_PATH).toBe("/umbraco/management/api/v1/umbfy/content-studio/ai/workspace");
  });

  it("backoffice manifest loads the built bundle from the package's App_Plugins folder", () => {
    const pkg = JSON.parse(readFileSync(join(root, "public/umbraco-package.json"), "utf8")) as {
      id: string;
      version: string;
      extensions: Array<{ type: string; js: string }>;
    };
    expect(pkg.id).toBe("UMBFY.Umbraco.ContentStudio");
    expect(pkg.version).toBe("0.3.19");
    expect(pkg.extensions).toEqual([
      expect.objectContaining({ type: "bundle", js: "/App_Plugins/UMBFY.ContentStudio/umbfy-content-studio.js" }),
    ]);
  });

  it("shows Business Intelligence in the Content section", () => {
    const dashboard = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS);
    expect(dashboard?.type).toBe("dashboard");
    expect(dashboard?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(dashboard?.meta).toMatchObject({
      pathname: "content-studio-business-intelligence",
      label: "#contentStudio_biDashboardLabel",
    });
  });

  it("business intelligence element declares default and element exports for the extension loader", () => {
    const source = readFileSync(
      join(root, "src/components/content-studio-business-intelligence.element.ts"),
      "utf8",
    );
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
  });

  it("business profiles routes sit under the Content Studio API root", () => {
    expect(CONTENT_STUDIO_BUSINESS_PROFILES_PATH).toBe(
      "/umbraco/management/api/v1/umbfy/content-studio/business-profiles",
    );
  });
});
