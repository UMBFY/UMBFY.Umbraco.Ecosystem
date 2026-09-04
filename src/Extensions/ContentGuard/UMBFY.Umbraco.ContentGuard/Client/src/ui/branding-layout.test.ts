import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");

function readSrc(relativePath: string): string {
  return readFileSync(resolve(root, relativePath), "utf8");
}

describe("UMBFY feature branding layout", () => {
  it("Where Used / Impact / Content Health use feature shell without header attribution", () => {
    const whereUsed = readSrc("components/where-used.element.ts");
    const impact = readSrc("components/impact.element.ts");
    const health = readSrc("components/content-guard-dashboard.element.ts");

    for (const src of [whereUsed, impact, health]) {
      expect(src).toContain("umbfy-feature-shell");
      expect(src).toContain("umbfy-package-header");
      expect(src).not.toContain("show-attribution");
    }
  });

  it("package header uses small UMBFY mark and Umbraco-native hierarchy", () => {
    const header = readSrc("ui/umbfy-package-header.element.ts");
    expect(header).toContain('size="sm"');
    expect(header).toContain("brand-line");
    expect(header).toContain("class=\"package\"");
    expect(header).toContain("class=\"feature\"");
    expect(header).not.toContain("showAttribution");
    expect(header).not.toContain("contentGuard_brand_poweredBy");
    expect(header).not.toContain("size=\"md\"");
  });

  it("feature shell keeps footer at bottom without fixed overlay", () => {
    const shell = readSrc("ui/umbfy-feature-shell.element.ts");
    const footer = readSrc("ui/umbfy-feature-footer.element.ts");
    expect(shell).toContain("umbfy-feature-footer");
    expect(shell).toContain("min-height: 100%");
    expect(shell).not.toMatch(/(?<!min-)height:\s*100%/);
    expect(shell).toContain("flex: 1 0 auto");
    expect(shell).not.toContain("position: fixed");
    expect(footer).toContain("margin-top: auto");
    expect(footer).toContain("umbfy-brand-mark");
    expect(footer).toContain("contentGuard_brand_poweredBy");
    expect(footer).not.toContain("position: fixed");
    expect(footer).not.toContain("avatars.githubusercontent.com");
  });

  it("brand mark uses local UMBFY logo asset", () => {
    const mark = readSrc("ui/umbfy-brand-mark.element.ts");
    expect(mark).toContain("UMBFY_BRAND_MARK_SRC");
    expect(mark).not.toContain("UMBFY_PACKAGE_ICON_SRC");
    expect(mark).not.toContain("avatars.githubusercontent.com");
  });
});
