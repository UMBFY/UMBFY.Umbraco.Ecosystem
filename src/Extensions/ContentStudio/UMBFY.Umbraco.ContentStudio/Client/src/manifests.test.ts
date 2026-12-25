import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";
import {
  CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
  CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_APPLY_PATH,
  CONTENT_STUDIO_AI_CONNECTIONS_PATH,
  CONTENT_STUDIO_AI_CONSENT_PATH,
  CONTENT_STUDIO_AI_JOBS_PATH,
  CONTENT_STUDIO_AI_PROPOSALS_PATH,
  CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS,
  CONTENT_STUDIO_REQUEST_MODAL_ALIAS,
  CONTENT_STUDIO_REQUESTS_HEADER_APP_ALIAS,
  CONTENT_STUDIO_REQUESTS_MODAL_ALIAS,
  CONTENT_STUDIO_AI_WORKSPACE_PATH,
  CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILES_PATH,
  CONTENT_STUDIO_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_HEALTH_PATH,
  CONTENT_STUDIO_HEALTH_SUMMARY_PATH,
  CONTENT_STUDIO_LOCALIZATION_ALIAS,
  CONTENT_STUDIO_MAPPINGS_PATH,
  CONTENT_STUDIO_NAV_ITEMS,
  CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
  CONTENT_STUDIO_SECTION_ALIAS,
  CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS,
} from "./constants.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");

describe("Content Studio manifests", () => {
  it("registers a dedicated Content Studio section", () => {
    const section = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_SECTION_ALIAS);
    expect(section?.type).toBe("section");
    expect(section?.meta).toMatchObject({
      pathname: "content-studio",
      label: "#contentStudio_sectionLabel",
    });
  });

  it("registers the grouped Studio section views", () => {
    for (const item of CONTENT_STUDIO_NAV_ITEMS) {
      const view = bundleManifests.find((m) => m.alias === item.alias);
      expect(view?.type).toBe("sectionView");
      expect(view?.conditions).toEqual([
        { alias: "Umb.Condition.SectionAlias", match: CONTENT_STUDIO_SECTION_ALIAS },
      ]);
      expect(view?.meta).toMatchObject({
        pathname: item.pathname,
        icon: item.icon,
      });
    }
  });

  it("weights overview above other Studio section views", () => {
    const overview = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS);
    const otherWeights = bundleManifests
      .filter((m) => m.type === "sectionView" && m.alias !== CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS)
      .map((m) => (m.weight as number) ?? 0);
    expect(overview?.weight).toBe(100);
    expect(Math.max(...otherWeights)).toBeLessThan(100);
  });

  it("keeps localization, workspace views, legacy redirects and AI modals", () => {
    const aliases = bundleManifests.map((m) => m.alias);
    expect(aliases).toEqual(
      expect.arrayContaining([
        CONTENT_STUDIO_LOCALIZATION_ALIAS,
        CONTENT_STUDIO_SECTION_ALIAS,
        CONTENT_STUDIO_DASHBOARD_ALIAS,
        CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
        CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
        CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
        CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
        CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS,
        CONTENT_STUDIO_REQUESTS_HEADER_APP_ALIAS,
        CONTENT_STUDIO_REQUEST_MODAL_ALIAS,
        CONTENT_STUDIO_REQUESTS_MODAL_ALIAS,
        CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
        CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
        CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS,
        CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
        CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
        CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
        CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
      ]),
    );
  });

  it("uses the package alias prefix for every extension", () => {
    for (const manifest of bundleManifests) {
      expect(manifest.alias.startsWith("Umbfy.ContentStudio.")).toBe(true);
    }
  });

  it("keeps legacy Content/Settings dashboards as permission-aware migration bridges", () => {
    const dashboard = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_DASHBOARD_ALIAS);
    expect(dashboard?.type).toBe("dashboard");
    expect(dashboard?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(String(dashboard?.element)).toContain("legacy-redirect");

    const mappings = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS);
    expect(mappings?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Settings" }]);
    expect(String(mappings?.element)).toContain("legacy-redirect");

    const providers = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS);
    expect(providers?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Settings" }]);

    const bi = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS);
    expect(bi?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
  });

  it("legacy bridge checks Studio section access before redirecting", () => {
    const source = readFileSync(
      join(root, "src/components/studio/content-studio-legacy-redirect.element.ts"),
      "utf8",
    );
    expect(source).toContain("UMB_CURRENT_USER_CONTEXT");
    expect(source).toContain("allowedSections");
    expect(source).toContain("CONTENT_STUDIO_SECTION_ALIAS");
    expect(source).toContain("cs-legacy-compat");
  });

  it("adds one Content Studio tab to the page editor and one to the document type editor", () => {
    const views = bundleManifests.filter((m) => m.type === "workspaceView");
    expect(views.map((v) => v.alias)).toEqual([
      CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
      CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_VIEW_ALIAS,
    ]);
    expect(views[1].conditions).toEqual([
      { alias: "Umb.Condition.WorkspaceAlias", match: "Umb.Workspace.DocumentType" },
    ]);
    expect(views[0].conditions).toEqual([{ alias: "Umb.Condition.WorkspaceAlias", match: "Umb.Workspace.Document" }]);
    const source = readFileSync(join(root, "src/components/requests/content-studio-document.element.ts"), "utf8");
    for (const element of ["ai-studio", "workspace", "request-list"])
      expect(source).toContain(`<umbfy-content-studio-${element}`);
  });

  it("offers the page action only to people who may change the page, and not in the bin", () => {
    const action = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS);
    expect(action?.forEntityTypes).toEqual(["document"]);
    expect(action?.conditions).toEqual([
      { alias: "Umb.Condition.UserPermission.Document", allOf: ["Umb.Document.Update"] },
      { alias: "Umb.Condition.EntityIsNotTrashed" },
    ]);
  });

  it("section, overview, dashboard, workspace and BI elements declare default and element exports", () => {
    for (const relative of [
      "src/ui/umbfy-content-studio-section.element.ts",
      "src/ui/umbfy-content-studio-section-main-views.element.ts",
      "src/components/studio/content-studio-studio-overview.element.ts",
      "src/components/studio/content-studio-view-host.element.ts",
      "src/components/studio/content-studio-legacy-redirect.element.ts",
      "src/components/content-studio-dashboard.element.ts",
      "src/components/content-studio-mappings-settings.element.ts",
      "src/components/content-studio-workspace.element.ts",
      "src/components/content-studio-ai-studio.element.ts",
      "src/components/requests/content-studio-document.element.ts",
      "src/components/requests/content-studio-requests-header-app.element.ts",
      "src/components/content-studio-business-intelligence.element.ts",
    ]) {
      const source = readFileSync(join(root, relative), "utf8");
      expect(source).toMatch(/export default \w+/);
      expect(source).toMatch(/export \{ \w+ as element \}/);
    }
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
    expect(pkg.version).toBe("0.4.1");
    expect(pkg.extensions).toEqual([
      expect.objectContaining({ type: "bundle", js: "/App_Plugins/UMBFY.ContentStudio/umbfy-content-studio.js" }),
    ]);
  });

  it("business profiles routes sit under the Content Studio API root", () => {
    expect(CONTENT_STUDIO_BUSINESS_PROFILES_PATH).toBe(
      "/umbraco/management/api/v1/umbfy/content-studio/business-profiles",
    );
  });
});
