import { describe, expect, it } from "vitest";
import { resolveTargetKind } from "./safe-delete.api.js";

describe("safe-delete.api helpers", () => {
  it("resolves media and content target kinds", () => {
    expect(resolveTargetKind("media")).toBe("media");
    expect(resolveTargetKind("document")).toBe("content");
    expect(resolveTargetKind(undefined)).toBe("content");
  });
});
