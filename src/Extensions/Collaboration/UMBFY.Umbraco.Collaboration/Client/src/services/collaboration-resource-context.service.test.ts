import { describe, expect, it } from "vitest";
import { CollaborationResourceContextService } from "./collaboration-resource-context.service.js";

describe("CollaborationResourceContextService", () => {
  it("maps document entity to content claim", () => {
    expect(
      CollaborationResourceContextService.toClaim(
        "document",
        "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      ),
    ).toEqual({
      resourceType: "content",
      resourceId: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    });
  });

  it("maps media entity to media claim", () => {
    expect(
      CollaborationResourceContextService.toClaim("media", "11111111-2222-3333-4444-555555555555"),
    ).toEqual({
      resourceType: "media",
      resourceId: "11111111-2222-3333-4444-555555555555",
    });
  });

  it("ignores unsupported entity types and empty uniques", () => {
    expect(CollaborationResourceContextService.toClaim("member", "x")).toBeUndefined();
    expect(CollaborationResourceContextService.toClaim("document", "")).toBeUndefined();
    expect(CollaborationResourceContextService.toClaim("document", null)).toBeUndefined();
  });
});
