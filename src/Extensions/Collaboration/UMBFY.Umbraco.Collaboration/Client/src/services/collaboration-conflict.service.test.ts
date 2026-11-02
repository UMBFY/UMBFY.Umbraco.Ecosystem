import { describe, expect, it, beforeEach } from "vitest";
import { CollaborationConflictGuard } from "./collaboration-conflict.service.js";
import {
  collaborationRealtimeClient,
  formatConflictMessage,
  type CollaborationConflictInfo,
} from "./collaboration-realtime.client.js";

function conflict(
  partial: Partial<CollaborationConflictInfo> &
    Pick<CollaborationConflictInfo, "state">,
): CollaborationConflictInfo {
  return {
    detectionAvailable: true,
    hasUnsavedChanges: false,
    ...partial,
  };
}

describe("CollaborationConflictGuard", () => {
  beforeEach(() => {
    collaborationRealtimeClient.resetForTests();
  });

  it("shows update available for clean remote change", () => {
    const message = CollaborationConflictGuard.buildMessage(
      conflict({ state: "RemoteChangeAvailable" }),
    );
    expect(message).toContain("newer version");
  });

  it("shows conflict warning for dirty remote change", () => {
    const message = CollaborationConflictGuard.buildMessage(
      conflict({ state: "ConflictRisk", hasUnsavedChanges: true }),
    );
    expect(message).toContain("changed while you were editing");
    expect(message).toContain("unsaved changes are still here");
  });

  it("does not auto-reload and warns before destructive reload", () => {
    expect(CollaborationConflictGuard.saveAttemptInterceptionSupported).toBe(
      false,
    );
    expect(
      CollaborationConflictGuard.shouldWarnBeforeReload(
        conflict({ state: "ConflictRisk", hasUnsavedChanges: true }),
      ),
    ).toBe(true);
  });

  it("keeps underlying stale state after UI dismiss", () => {
    collaborationRealtimeClient.applyConflictStateForTests({
      state: "ConflictRisk",
      detectionAvailable: true,
      hasUnsavedChanges: true,
      baselineRevision: "125",
      latestRevision: "126",
      resourceKey: "content:1",
      displayName: "About Us",
    });

    expect(collaborationRealtimeClient.currentConflict?.state).toBe(
      "ConflictRisk",
    );
    expect(collaborationRealtimeClient.visibleConflict?.state).toBe(
      "ConflictRisk",
    );

    collaborationRealtimeClient.dismissConflictUi();
    expect(collaborationRealtimeClient.visibleConflict).toBeUndefined();
    expect(collaborationRealtimeClient.currentConflict?.state).toBe(
      "ConflictRisk",
    );
    expect(
      formatConflictMessage(collaborationRealtimeClient.currentConflict!),
    ).toContain("changed while you were editing");
  });

  it("resource change clears old conflict warning", async () => {
    collaborationRealtimeClient.applyConflictStateForTests({
      state: "RemoteChangeAvailable",
      detectionAvailable: true,
      resourceKey: "content:1",
    });
    expect(collaborationRealtimeClient.currentConflict).toBeTruthy();
    await collaborationRealtimeClient.clearCurrentResource();
    expect(collaborationRealtimeClient.currentConflict).toBeUndefined();
  });

  it("disposal removes conflict listeners without duplicates", () => {
    const seen: Array<CollaborationConflictInfo | undefined> = [];
    const unsub = collaborationRealtimeClient.onConflictStateChange((c) => {
      seen.push(c);
    });
    collaborationRealtimeClient.applyConflictStateForTests({
      state: "RemoteChangeAvailable",
      detectionAvailable: true,
    });
    unsub();
    collaborationRealtimeClient.applyConflictStateForTests({
      state: "ConflictRisk",
      detectionAvailable: true,
      hasUnsavedChanges: true,
    });
    expect(seen.some((c) => c?.state === "RemoteChangeAvailable")).toBe(true);
    expect(seen.some((c) => c?.state === "ConflictRisk")).toBe(false);
  });

  it("multiple events dedupe visible warning message helpers", () => {
    const a = formatConflictMessage(
      conflict({ state: "ConflictRisk", latestRevision: "126" }),
    );
    const b = formatConflictMessage(
      conflict({ state: "ConflictRisk", latestRevision: "126" }),
    );
    expect(a).toBe(b);
  });

  it("quietly refreshes baseline for own-write races when workspace is clean", () => {
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "ConflictRisk",
        workspaceDirty: false,
      }),
    ).toBe(true);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "ConflictRisk",
        workspaceDirty: true,
      }),
    ).toBe(false);
    // Other collaborators' clean RemoteChangeAvailable must still prompt review.
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "RemoteChangeAvailable",
        workspaceDirty: false,
      }),
    ).toBe(false);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "RemoteChangeAvailable",
        workspaceDirty: false,
        ownPersistGrace: true,
      }),
    ).toBe(true);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "RemoteChangeAvailable",
        workspaceDirty: true,
        ownPersistGrace: true,
      }),
    ).toBe(false);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "ConflictRisk",
        workspaceDirty: false,
        soloEditor: true,
      }),
    ).toBe(true);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "RemoteChangeAvailable",
        workspaceDirty: false,
        soloEditor: true,
      }),
    ).toBe(true);
    expect(
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: "ConflictRisk",
        workspaceDirty: true,
        soloEditor: true,
      }),
    ).toBe(false);
  });
});
