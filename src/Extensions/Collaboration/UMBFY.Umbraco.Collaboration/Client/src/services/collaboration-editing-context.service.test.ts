import {
  COLLABORATION_HEADER_TRIGGER_CLASS,
  headerAppButtonStylesTargetTriggerOnly,
} from "../components/collaboration-header-app.styles.js";
import { CollaborationConflictGuard } from "./collaboration-conflict.service.js";
import {
  CollaborationEditingContextService,
  CollaborationEditingDirtyTracker,
  NativePersistenceTracker,
} from "./collaboration-editing-context.service.js";
import {
  collaborationRealtimeClient,
  type ResourceCollaborator,
} from "./collaboration-realtime.client.js";
import { describe, expect, it, beforeEach } from "vitest";

function collaborator(
  partial: Partial<ResourceCollaborator> &
    Pick<ResourceCollaborator, "userKey" | "displayName" | "activity">,
): ResourceCollaborator {
  return {
    status: "Online",
    hasUnsavedChanges: partial.activity === "UnsavedChanges",
    sessionCount: 1,
    ...partial,
  };
}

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
      collaborator({
        userKey: "self",
        displayName: "Me",
        activity: "Viewing",
      }),
      collaborator({
        userKey: "sarah",
        displayName: "Sarah",
        activity: "Editing",
      }),
      collaborator({
        userKey: "john",
        displayName: "John",
        activity: "UnsavedChanges",
        hasUnsavedChanges: true,
      }),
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

  it("excludes self collaborator from warnings", () => {
    const selfEditing = [
      collaborator({
        userKey: "self",
        displayName: "Harikrushna Parmar",
        activity: "UnsavedChanges",
        hasUnsavedChanges: true,
      }),
    ];
    expect(
      CollaborationEditingContextService.buildWarningMessage(selfEditing, "self"),
    ).toBeUndefined();
  });

  it("shows other collaborator Editing", () => {
    expect(
      CollaborationEditingContextService.buildWarningMessage(
        [
          collaborator({
            userKey: "self",
            displayName: "Me",
            activity: "Viewing",
          }),
          collaborator({
            userKey: "sarah",
            displayName: "Sarah",
            activity: "Editing",
          }),
        ],
        "self",
      ),
    ).toBe("Sarah is editing this page.");
  });

  it("shows other collaborator UnsavedChanges", () => {
    expect(
      CollaborationEditingContextService.buildWarningMessage(
        [
          collaborator({
            userKey: "john",
            displayName: "John",
            activity: "UnsavedChanges",
            hasUnsavedChanges: true,
          }),
        ],
        "self",
      ),
    ).toBe("John has unsaved changes on this page.");
  });
});

describe("CollaborationEditingDirtyTracker", () => {
  let tracker: CollaborationEditingDirtyTracker;

  beforeEach(() => {
    tracker = new CollaborationEditingDirtyTracker();
  });

  it("ignores transient dirty=true during hydration and stays Viewing", () => {
    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: false,
        hasUnpersistedChanges: true,
      }),
    ).toBe("Viewing");
    expect(tracker.armed).toBe(false);
    expect(tracker.hadUnpersistedChanges).toBe(false);

    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: true,
      }),
    ).toBe("Viewing");
    expect(tracker.armed).toBe(false);
  });

  it("arms dirty tracking after a clean persisted baseline", () => {
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: true,
    });
    expect(tracker.armed).toBe(false);

    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: false,
      }),
    ).toBe("Viewing");
    expect(tracker.armed).toBe(true);
  });

  it("publishes UnsavedChanges on first post-baseline dirty=true", () => {
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: false,
    });
    expect(tracker.armed).toBe(true);

    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: true,
      }),
    ).toBe("UnsavedChanges");
  });

  it("publishes Editing on dirty→clean after a genuine edit", () => {
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: false,
    });
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: true,
    });

    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: false,
      }),
    ).toBe("Editing");
  });

  it("resets state when the resource key changes", () => {
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: false,
    });
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: true,
    });
    expect(tracker.hadUnpersistedChanges).toBe(true);

    expect(
      tracker.evaluate({
        resourceKey: "contact",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: false,
      }),
    ).toBe("Viewing");
    expect(tracker.resourceKey).toBe("contact");
    expect(tracker.hadUnpersistedChanges).toBe(false);
    expect(tracker.armed).toBe(true);
  });

  it("reopening a clean resource starts Viewing", () => {
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: false,
    });
    tracker.evaluate({
      resourceKey: "about-us",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: true,
    });

    tracker.reset("about-us");
    expect(
      tracker.evaluate({
        resourceKey: "about-us",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: false,
      }),
    ).toBe("Viewing");
    expect(tracker.armed).toBe(true);
    expect(tracker.hadUnpersistedChanges).toBe(false);
  });

  it("does not ignore the first genuine edit after arming", () => {
    // Transient dirty then clean baseline, then first real edit.
    tracker.evaluate({
      resourceKey: "media-1",
      isNew: false,
      hasData: false,
      hasPersistedData: false,
      hasUnpersistedChanges: true,
    });
    tracker.evaluate({
      resourceKey: "media-1",
      isNew: false,
      hasData: true,
      hasPersistedData: true,
      hasUnpersistedChanges: false,
    });
    expect(tracker.armed).toBe(true);

    expect(
      tracker.evaluate({
        resourceKey: "media-1",
        isNew: false,
        hasData: true,
        hasPersistedData: true,
        hasUnpersistedChanges: true,
      }),
    ).toBe("UnsavedChanges");
  });
});

describe("self warning vs Conflict Guard multi-tab safety", () => {
  beforeEach(() => {
    collaborationRealtimeClient.resetForTests();
  });

  it("self-toast suppression does not disable same-user ConflictRisk protection", () => {
    collaborationRealtimeClient.setAuthenticatedUserKeyForTests("self");

    const selfUnsaved = [
      collaborator({
        userKey: "self",
        displayName: "Me",
        activity: "UnsavedChanges",
        hasUnsavedChanges: true,
        sessionCount: 2, // two tabs aggregated by userKey
      }),
    ];

    expect(
      CollaborationEditingContextService.buildWarningMessage(
        selfUnsaved,
        collaborationRealtimeClient.authenticatedUserKey,
      ),
    ).toBeUndefined();

    // COL-06 conflict messaging / reload warning remain independent of warning filter.
    expect(
      CollaborationConflictGuard.buildMessage({
        state: "ConflictRisk",
        detectionAvailable: true,
        hasUnsavedChanges: true,
        displayName: "About Us",
      }),
    ).toContain("changed while you were editing");

    expect(
      CollaborationConflictGuard.shouldWarnBeforeReload({
        state: "ConflictRisk",
        detectionAvailable: true,
        hasUnsavedChanges: true,
      }),
    ).toBe(true);
  });
});

describe("Team Pulse header trigger button scoping", () => {
  it("scopes Header App styles to the trigger class only", () => {
    expect(COLLABORATION_HEADER_TRIGGER_CLASS).toBe("header-trigger");

    const scoped = `
      .header-trigger {
        font-size: 18px;
        --uui-button-background-color: var(--umb-header-app-button-background-color, transparent);
      }
    `;
    expect(headerAppButtonStylesTargetTriggerOnly(scoped)).toBe(true);

    const globalLeak = `
      uui-button {
        font-size: 18px;
        --uui-button-background-color: var(--umb-header-app-button-background-color, transparent);
      }
    `;
    expect(headerAppButtonStylesTargetTriggerOnly(globalLeak)).toBe(false);
  });
});

describe("NativePersistenceTracker", () => {
  const data = (unique: string, updateDate: string) => ({ unique, variants: [{ updateDate }] });
  it("does not treat undo or initial hydration as a save", () => {
    const tracker = new NativePersistenceTracker();
    expect(tracker.evaluate("a", data("a", "1"), false, true)).toBe(false);
    expect(tracker.evaluate("a", data("a", "1"), true, false)).toBe(false);
    expect(tracker.evaluate("a", data("a", "1"), true, true)).toBe(false);
  });
  it("uses changed native persisted metadata once after the workspace becomes clean", () => {
    const tracker = new NativePersistenceTracker();
    tracker.evaluate("a", data("a", "1"), true, true);
    expect(tracker.evaluate("a", data("a", "2"), true, false)).toBe(false);
    expect(tracker.evaluate("a", data("a", "2"), true, true)).toBe(true);
    expect(tracker.evaluate("a", data("a", "2"), true, true)).toBe(false);
  });
  it("does not carry evidence from navigation or mismatched workspace data", () => {
    const tracker = new NativePersistenceTracker();
    tracker.evaluate("a", data("a", "1"), true, true);
    tracker.evaluate("a", data("a", "2"), true, false);
    expect(tracker.evaluate("b", data("a", "2"), true, true)).toBe(false);
    expect(tracker.evaluate("b", data("b", "3"), true, true)).toBe(false);
  });
});
