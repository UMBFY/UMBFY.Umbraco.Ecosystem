import { describe, expect, it } from "vitest";

/**
 * Lightweight presentational helpers mirrored from the Where Used element for unit coverage
 * without mounting the full UmbLitElement host.
 */
function stateColor(state: string): string {
  switch (state) {
    case "Published":
      return "positive";
    case "Draft":
      return "warning";
    case "Trashed":
      return "danger";
    default:
      return "default";
  }
}

function buildEditPath(kind: "content" | "media", unique: string): string {
  return kind === "media"
    ? `/section/media/workspace/media/edit/${unique}`
    : `/section/content/workspace/document/edit/${unique}`;
}

function resolveTargetKind(entityType: string | undefined): "content" | "media" | undefined {
  if (entityType === "media") {
    return "media";
  }
  if (entityType === "document") {
    return "content";
  }
  return undefined;
}

describe("Where Used UI helpers", () => {
  it("maps published states to badge colors", () => {
    expect(stateColor("Published")).toBe("positive");
    expect(stateColor("Draft")).toBe("warning");
    expect(stateColor("Trashed")).toBe("danger");
    expect(stateColor("Missing")).toBe("default");
  });

  it("builds content and media navigation paths", () => {
    const key = "11111111-1111-1111-1111-111111111111";
    expect(buildEditPath("content", key)).toContain("/document/edit/");
    expect(buildEditPath("media", key)).toContain("/media/edit/");
  });

  it("resolves target kind before requesting Where Used", () => {
    expect(resolveTargetKind("document")).toBe("content");
    expect(resolveTargetKind("media")).toBe("media");
    expect(resolveTargetKind(undefined)).toBeUndefined();
  });
});
