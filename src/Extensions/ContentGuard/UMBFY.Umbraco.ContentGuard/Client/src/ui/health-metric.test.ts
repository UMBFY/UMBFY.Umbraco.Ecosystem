import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");

function readSrc(relativePath: string): string {
  return readFileSync(resolve(root, relativePath), "utf8");
}

describe("umbfy-health-metric", () => {
  const metric = readSrc("ui/umbfy-health-metric.element.ts");

  it("renders individual cards with label left and large value right", () => {
    expect(metric).toContain("@customElement(\"umbfy-health-metric\")");
    expect(metric).toContain("class=\"label\"");
    expect(metric).toContain("class=\"value\"");
    expect(metric).toContain("flex-direction: row");
    expect(metric).toContain("justify-content: space-between");
    expect(metric).toContain("text-align: right");
    expect(metric).toContain("tone");
    expect(metric).toContain("metric--muted");
    expect(metric).toContain("metric--warning");
    expect(metric).toContain("metric--danger");
  });
});
