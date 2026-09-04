import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");

function readSrc(relativePath: string): string {
  return readFileSync(resolve(root, relativePath), "utf8");
}

describe("umbfy-health-metric", () => {
  const metric = readSrc("ui/umbfy-health-metric.element.ts");

  it("renders compact dashboard metric tiles with label and value", () => {
    expect(metric).toContain("@customElement(\"umbfy-health-metric\")");
    expect(metric).toContain("class=\"label\"");
    expect(metric).toContain("class=\"value\"");
    expect(metric).toContain("tone");
    expect(metric).toContain("metric--muted");
    expect(metric).toContain("metric--warning");
    expect(metric).toContain("metric--danger");
  });
});
