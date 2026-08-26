import { describe, expect, it } from "vitest";
import { CollaborationEditingContextService } from "./collaboration-editing-context.service.js";
import type { ResourceCollaborator } from "./collaboration-realtime.client.js";

describe("CollaborationEditingContextService", () => {
  it("defaults to Viewing without dirty evidence", () => {
    expect(
      CollaborationEditingContextService.deriveActivity({
        hasUnpersistedChanges: false,
        hadUnpersistedChanges: false,
      }),
    ).toBe("Viewing");
  });

  it("maps dirty state to UnsavedChanges", () => {
    expect(
      CollaborationEditingContextService.deriveActivity({
        hasUnpersistedChanges: true,
        hadUnpersistedChanges: false,
      }),
    ).toBe("UnsavedChanges");
  });

  it("maps clean-after-dirty to Editing", () => {
    expect(
      CollaborationEditingContextService.deriveActivity({
        hasUnpersistedChanges: false,
        hadUnpersistedChanges: true,
      }),
    ).toBe("Editing");
  });

  it("builds non-blocking editing warning with strongest state", () => {
    const collaborators: ResourceCollaborator[] = [
      {
        userKey: "self",
        displayName: "Me",
        status: "Online",
        activity: "Viewing",
        hasUnsavedChanges: false,
        sessionCount: 1,
      },
      {
        userKey: "sarah",
        displayName: "Sarah",
        status: "Online",
        activity: "Editing",
        hasUnsavedChanges: false,
        sessionCount: 1,
      },
      {
        userKey: "john",
        displayName: "John",
        status: "Online",
        activity: "UnsavedChanges",
        hasUnsavedChanges: true,
        sessionCount: 1,
      },
    ];

    expect(
      CollaborationEditingContextService.buildWarningMessage(collaborators, "self"),
    ).toBe("John has unsaved changes on this page.");

    expect(
      CollaborationEditingContextService.buildWarningMessage(
        collaborators.filter((c) => c.userKey !== "john"),
        "self",
      ),
    ).toBe("Sarah is editing this page.");

    expect(
      CollaborationEditingContextService.buildWarningMessage(
        collaborators.filter((c) => c.userKey === "self"),
        "self",
      ),
    ).toBeUndefined();
  });
});
