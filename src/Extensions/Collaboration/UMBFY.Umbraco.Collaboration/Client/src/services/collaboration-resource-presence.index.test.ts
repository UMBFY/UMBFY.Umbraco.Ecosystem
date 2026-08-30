import { describe, expect, it } from "vitest";
import {
  accessiblePresenceLabel,
  collaboratorsFromBucket,
  createEmptyResourcePresenceIndex,
  strongestActivityForBucket,
  uniqueCollaboratorCount,
  upsertResourceUsers,
} from "./collaboration-resource-presence.index.js";

describe("resource presence index", () => {
  it("dedupes users per resource by userKey (tabs do not inflate count)", () => {
    let index = createEmptyResourcePresenceIndex();
    index = upsertResourceUsers(
      index,
      {
        resourceKey: "content:aaa",
        resourceType: "content",
        resourceId: "aaa",
        displayName: "About Us",
      },
      [
        {
          userKey: "sarah",
          displayName: "Sarah",
          sessionCount: 2,
          activity: "Editing",
        },
      ],
    );
    expect(uniqueCollaboratorCount(index.get("content:aaa"))).toBe(1);
    expect(strongestActivityForBucket(index.get("content:aaa"))).toBe("Editing");
  });

  it("allows the same user on multiple resources", () => {
    let index = createEmptyResourcePresenceIndex();
    index = upsertResourceUsers(
      index,
      {
        resourceKey: "content:a",
        resourceType: "content",
        resourceId: "a",
        displayName: "About Us",
      },
      [{ userKey: "sarah", displayName: "Sarah", sessionCount: 1 }],
    );
    index = upsertResourceUsers(
      index,
      {
        resourceKey: "content:b",
        resourceType: "content",
        resourceId: "b",
        displayName: "News",
      },
      [{ userKey: "sarah", displayName: "Sarah", sessionCount: 1 }],
    );
    expect(uniqueCollaboratorCount(index.get("content:a"))).toBe(1);
    expect(uniqueCollaboratorCount(index.get("content:b"))).toBe(1);
  });

  it("clears empty buckets and builds accessible labels", () => {
    let index = createEmptyResourcePresenceIndex();
    index = upsertResourceUsers(
      index,
      {
        resourceKey: "media:m1",
        resourceType: "media",
        resourceId: "m1",
        displayName: "Logo",
      },
      [{ userKey: "a", displayName: "Ahmed" }],
    );
    expect(collaboratorsFromBucket(index.get("media:m1"))).toHaveLength(1);
    index = upsertResourceUsers(
      index,
      {
        resourceKey: "media:m1",
        resourceType: "media",
        resourceId: "m1",
        displayName: "Logo",
      },
      [],
    );
    expect(index.has("media:m1")).toBe(false);
    expect(accessiblePresenceLabel("About Us", 2)).toBe("2 collaborators on About Us");
  });
});
