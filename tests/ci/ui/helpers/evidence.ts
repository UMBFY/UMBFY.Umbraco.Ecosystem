import { mkdir, writeFile } from "node:fs/promises";
import path from "node:path";
import { test as base, type Page, type TestInfo } from "@playwright/test";

export const viewports = [
  { name: "desktop", width: 1440, height: 900 },
  { name: "tablet", width: 834, height: 1112 },
  { name: "mobile", width: 390, height: 844 },
] as const;

export interface SeedManifest {
  hostKind: string;
  installationProof: string;
  umbracoVersion: string;
  umbracoChannel: string;
  publicUrl: string;
  homePath: string;
  articlePath: string;
  homeKey: string;
  articleKey: string;
  homeName: string;
  articleName: string;
  homeSummary: string;
  articleSummary: string;
  packages: Array<{ id: string; version: string }>;
  inqivoEditors?: Record<string, { email: string; key: string }>;
  collaborationEditors?: Record<string, { email: string; key: string }>;
  collaborationBlockPage?: string | null;
  collaborationVariant?: { key: string; englishCulture: string; arabicCulture: string } | null;
}

export function evidenceRoot(): string {
  const root = process.env.UMBFY_CI_EVIDENCE;
  if (!root) {
    throw new Error("UMBFY_CI_EVIDENCE is required.");
  }
  return root;
}

export async function readSeed(): Promise<SeedManifest> {
  const file = process.env.UMBFY_CI_SEED_MANIFEST;
  if (!file) {
    throw new Error("UMBFY_CI_SEED_MANIFEST is required.");
  }
  const { readFile } = await import("node:fs/promises");
  return JSON.parse(await readFile(file, "utf8")) as SeedManifest;
}

export async function capture(page: Page, testInfo: TestInfo, step: string): Promise<string> {
  const channel = process.env.UMBFY_CI_UMBRACO_CHANNEL ?? "unknown";
  const viewport = `${page.viewportSize()?.width ?? 0}x${page.viewportSize()?.height ?? 0}`;
  const scenario = testInfo.title.replace(/[^a-z0-9]+/gi, "-").replace(/^-|-$/g, "").toLowerCase();
  const fileName = [
    "UMBFY.Umbraco.Ecosystem",
    "validation-host",
    scenario,
    `umbraco-${channel}`,
    "chromium",
    viewport,
    step,
  ].join("__") + ".png";
  const directory = path.join(evidenceRoot(), "screenshots");
  await mkdir(directory, { recursive: true });
  const imagePath = path.join(directory, fileName);
  await page.screenshot({ path: imagePath, fullPage: true, animations: "disabled" });
  const metadata = {
    repository: "UMBFY/UMBFY.Umbraco.Ecosystem",
    scenario: testInfo.title,
    step,
    umbracoChannel: channel,
    browser: "chromium",
    viewport,
    url: page.url(),
    capturedAt: new Date().toISOString(),
  };
  await writeFile(`${imagePath}.json`, JSON.stringify(metadata, null, 2));
  await testInfo.attach(`${step} ${viewport}`, { path: imagePath, contentType: "image/png" });
  return imagePath;
}

export const test = base.extend({
  page: async ({ page }, use, testInfo) => {
    await use(page);
    if (testInfo.status !== testInfo.expectedStatus) {
      await capture(page, testInfo, "failure").catch(() => undefined);
    }
  },
});

export { expect } from "@playwright/test";
