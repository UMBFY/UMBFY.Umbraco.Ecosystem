import { readdirSync, readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import en from "./en.js";

const src = join(dirname(fileURLToPath(import.meta.url)), "..");

function termsUsedIn(relative: string): string[] {
  const source = readFileSync(join(src, relative), "utf8");
  return [...source.matchAll(/contentStudio_(\w+)/g)].map((match) => match[1]);
}

/** Screens that write only the short name: `#term("bpSave")`, or a list of fields with `label: "bpSeo"`. */
function shortTermsUsedIn(folder: string): string[] {
  return readdirSync(join(src, folder))
    .filter((name) => name.endsWith(".ts") && !name.endsWith(".test.ts"))
    .flatMap((name) => [...readFileSync(join(src, folder, name), "utf8").matchAll(/"(b[ip][A-Z]\w+)"/g)].map((match) => match[1]));
}

describe("Content Studio English localization", () => {
  it("has a non-empty value for every key", () => {
    for (const [key, value] of Object.entries(en.contentStudio)) {
      expect(value.trim().length, key).toBeGreaterThan(0);
    }
  });

  it("defines every term the dashboard and manifests use", () => {
    const used = [
      ...termsUsedIn("components/content-studio-dashboard.element.ts"),
      ...termsUsedIn("components/content-studio-workspace.element.ts"),
      ...termsUsedIn("components/content-studio-health-detail.element.ts"),
      ...termsUsedIn("components/content-studio-mappings-settings.element.ts"),
      ...termsUsedIn("components/content-studio-ai-providers.element.ts"),
      ...termsUsedIn("components/studio/content-studio-ai-connectors.element.ts"),
      ...termsUsedIn("components/studio/content-studio-ai-defaults.element.ts"),
      ...termsUsedIn("components/studio/content-studio-ai-model-select.element.ts"),
      ...termsUsedIn("components/studio/content-studio-knowledge-choice.element.ts"),
      ...termsUsedIn("components/content-studio-ai-studio.element.ts"),
      ...termsUsedIn("modals/ai-connection-form.modal.element.ts"),
      ...termsUsedIn("modals/ai-consent.modal.element.ts"),
      ...termsUsedIn("modals/ai-models.modal.element.ts"),
      ...termsUsedIn("components/studio/content-studio-model-picker.element.ts"),
      ...termsUsedIn("modals/ai-preflight.modal.element.ts"),
      ...termsUsedIn("modals/proposal-review.modal.element.ts"),
      ...termsUsedIn("modals/apply-confirm.modal.element.ts"),
      ...termsUsedIn("modals/business-profile-create.modal.element.ts"),
      ...termsUsedIn("components/content-studio-business-intelligence.element.ts"),
      ...shortTermsUsedIn("components"),
      ...shortTermsUsedIn("components/business"),
      ...shortTermsUsedIn("components/discovery"),
      ...termsUsedIn("components/content-studio-bi-knowledge.element.ts"),
      ...termsUsedIn("components/discovery/content-studio-bi-discovery.element.ts"),
      ...readdirSync(join(src, "components/knowledge"))
        .filter((name) => name.endsWith(".element.ts"))
        .flatMap((name) => termsUsedIn(`components/knowledge/${name}`)),
      ...readdirSync(join(src, "components/discovery"))
        .filter((name) => name.endsWith(".element.ts"))
        .flatMap((name) => termsUsedIn(`components/discovery/${name}`)),
      ...readdirSync(join(src, "components/requests")).flatMap((name) => termsUsedIn(`components/requests/${name}`)),
      ...termsUsedIn("modals/content-request.modal.element.ts"),
      ...termsUsedIn("modals/content-requests.modal.element.ts"),
      ...termsUsedIn("components/health-terms.ts"),
      ...termsUsedIn("components/plan/content-studio-plan.element.ts"),
      ...termsUsedIn("components/plan/plan-note.ts"),
      ...termsUsedIn("manifests.ts"),
      ...termsUsedIn("ui/content-studio-studio-toolbar.element.ts"),
      ...termsUsedIn("ui/umbfy-content-studio-section-main-views.element.ts"),
      ...termsUsedIn("components/studio/content-studio-studio-overview.element.ts"),
      ...termsUsedIn("components/studio/content-studio-onboarding.element.ts"),
      ...termsUsedIn("components/studio/content-studio-legacy-redirect.element.ts"),
      ...termsUsedIn("components/studio/content-studio-knowledge-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-settings-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-content-explorer.element.ts"),
      ...termsUsedIn("components/studio/content-studio-health-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-proposals-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-proposals-workspace.helpers.ts"),
      ...termsUsedIn("components/studio/content-studio-activity-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-component-explorer.element.ts"),
      ...termsUsedIn("ui/content-studio-pager.element.ts"),
      ...termsUsedIn("components/studio/content-studio-ai-workspace.element.ts"),
      ...termsUsedIn("components/studio/content-studio-page-composer.element.ts"),
      ...termsUsedIn("components/studio/content-studio-page-content.element.ts"),
      ...termsUsedIn("components/studio/page-content.helpers.ts"),
      ...termsUsedIn("components/studio/content-studio-translation.element.ts"),
      ...termsUsedIn("components/studio/content-studio-data-protection-readiness.element.ts"),
      ...termsUsedIn("components/studio/semantic-role-labels.ts"),
    ];
    expect(used.length).toBeGreaterThan(0);
    for (const key of used) {
      expect(Object.keys(en.contentStudio)).toContain(key);
    }
  });
});
