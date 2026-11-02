import { describe, expect, it } from "vitest";
import {
  buildCurrentResourceRows,
  buildTeamPulseViewModel,
  buildTeamRows,
  COLLABORATION_HEADER_ICON,
  formatOnlineCount,
  initialsFor,
  resolveAttention,
} from "./collaboration-team-pulse.model.js";
import type {
  PresenceUser,
  ResourceCollaborator,
} from "./collaboration-realtime.client.js";

const users: PresenceUser[] = [
  {
    userKey: "s",
    displayName: "Sarah",
    status: "Online",
    lastSeenAt: "",
    lastActiveAt: "",
    activeSessionCount: 2,
  },
  {
    userKey: "j",
    displayName: "John",
    status: "Away",
    lastSeenAt: "",
    lastActiveAt: "",
    activeSessionCount: 1,
  },
];

describe("Team Pulse model", () => {
  it("uses icon-users and formats badge counts", () => {
    expect(COLLABORATION_HEADER_ICON).toBe("icon-users");
    expect(formatOnlineCount(4)).toBe("4");
    expect(formatOnlineCount(100)).toBe("99+");
    expect(initialsFor("Sarah Ahmed")).toBe("SA");
  });

  it("aggregates unique users once with extra location count", () => {
    const rows = buildTeamRows(
      users,
      new Map([["s", "About Us · Editing"]]),
    );
    expect(rows).toHaveLength(2);
    expect(rows[0]!.displayName).toBe("John");
    expect(rows[1]!.secondaryCount).toBe(1);
    expect(rows[1]!.primaryLine).toContain("About Us");
    expect(rows[1]!.primaryLine).toContain("Editing");
  });

  it("labels the authenticated session as You and sorts it first", () => {
    const rows = buildTeamRows(
      users,
      new Map([["s", "About Us · Editing"]]),
      "s",
    );
    expect(rows[0]!.displayName).toBe("You");
    expect(rows[0]!.userKey).toBe("s");
    expect(rows[1]!.displayName).toBe("John");
  });

  it("prioritizes unsaved collaborators on current resource", () => {
    const collaborators: ResourceCollaborator[] = [
      {
        userKey: "a",
        displayName: "Ahmed",
        status: "Online",
        activity: "Viewing",
        hasUnsavedChanges: false,
        sessionCount: 1,
      },
      {
        userKey: "m",
        displayName: "Maria",
        status: "Online",
        activity: "UnsavedChanges",
        hasUnsavedChanges: true,
        sessionCount: 1,
      },
    ];
    const rows = buildCurrentResourceRows(collaborators);
    expect(rows[0]!.displayName).toBe("Maria");
    expect(rows[0]!.primaryLine).toBe("Unsaved changes");
  });

  it("maps attention states without transport spam", () => {
    expect(
      resolveAttention({
        transportState: "Connected",
        conflict: {
          state: "ConflictRisk",
          detectionAvailable: true,
          hasUnsavedChanges: true,
        },
      }),
    ).toBe("conflict");
    expect(
      resolveAttention({
        transportState: "Reconnecting",
      }),
    ).toBe("reconnecting");
  });

  it("builds empty and current-resource first messaging", () => {
    const model = buildTeamPulseViewModel({
      users: [],
      locations: new Map(),
      collaborators: [],
      transportState: "Connected",
      presenceReady: true,
      currentResourceKey: undefined,
    });
    expect(model.emptyTeamMessage).toContain("only editor");
    expect(model.emptyResourceMessage).toContain("Open Content or Media");
    expect(model.accessibleLabel).toContain("0 users online");
    expect(model.presenceStatusLabel).toBe("0 online");
    expect(model.isInitializing).toBe(false);
  });

  it("does not stay on Connecting when transport is unavailable", () => {
    const model = buildTeamPulseViewModel({
      users: [],
      locations: new Map(),
      collaborators: [],
      transportState: "Disconnected",
      presenceReady: false,
      currentResourceKey: undefined,
    });
    expect(model.isInitializing).toBe(false);
    expect(model.presenceStatusLabel).toBe("Unavailable");
    expect(model.emptyTeamMessage).toContain("keep editing and publishing");
    expect(model.attention).toBe("unavailable");
  });

  it("shows initializing only while connecting before first snapshot", () => {
    const model = buildTeamPulseViewModel({
      users: [],
      locations: new Map(),
      collaborators: [],
      transportState: "Connecting",
      presenceReady: false,
      currentResourceKey: undefined,
    });
    expect(model.isInitializing).toBe(true);
    expect(model.presenceStatusLabel).toBe("Connecting…");
    expect(model.emptyTeamMessage).toBeUndefined();
  });

  it("treats Connected without hydration as Connecting, not Unavailable", () => {
    const model = buildTeamPulseViewModel({
      users: [],
      locations: new Map(),
      collaborators: [],
      transportState: "Connected",
      presenceReady: false,
      currentResourceKey: undefined,
    });
    expect(model.isInitializing).toBe(true);
    expect(model.presenceStatusLabel).toBe("Connecting…");
    expect(model.attention).not.toBe("unavailable");
  });

  it("filters Team Pulse to a single resource when focusResourceKey is set", () => {
    const model = buildTeamPulseViewModel({
      users,
      locations: new Map([["s", "About Us · Editing"]]),
      collaborators: [],
      transportState: "Connected",
      presenceReady: true,
      focusResourceKey: "content:about",
      focusResourceLabel: "About Us",
      focusCollaborators: [
        {
          userKey: "s",
          displayName: "Sarah",
          status: "Online",
          activity: "Editing",
          hasUnsavedChanges: false,
          sessionCount: 1,
        },
      ],
    });
    expect(model.isResourceFiltered).toBe(true);
    expect(model.currentResourceLabel).toBe("About Us");
    expect(model.currentResourceRows).toHaveLength(1);
    expect(model.teamRows).toHaveLength(0);
    expect(model.presenceStatusLabel).toBe("About Us");
  });
});
