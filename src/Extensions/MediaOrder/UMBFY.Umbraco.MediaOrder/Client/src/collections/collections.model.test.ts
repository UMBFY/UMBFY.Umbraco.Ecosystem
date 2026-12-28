import { describe, expect, it } from "vitest";
import {
  buildCollectionQuery,
  describeRange,
  pageCount,
  sanitiseDefinition,
  SMART_COLLECTIONS,
} from "./collections.model.js";

describe("collections model", () => {
  it("pages on the server with skip/take", () => {
    expect(buildCollectionQuery({ kind: "smart", id: "largeFiles" }, 3, 50, "")).toEqual({
      smartCollection: "largeFiles",
      skip: 100,
      take: 50,
    });
  });

  it("adds a trimmed search term only when present", () => {
    expect(buildCollectionQuery({ kind: "smart", id: "favorites" }, 1, 25, "  logo ").search).toBe("logo");
    expect(buildCollectionQuery({ kind: "smart", id: "favorites" }, 1, 25, "   ")).not.toHaveProperty("search");
  });

  it("drops paging and unknown keys from saved definitions", () => {
    const query = sanitiseDefinition({ skip: 9000, take: 9000, evil: "x", extensions: ["jpg"], search: "" });
    expect(query).toEqual({ extensions: ["jpg"] });
  });

  it("keeps import filters for the imported-media view", () => {
    const query = buildCollectionQuery(
      { kind: "adhoc", label: "Import", definition: { importOperationKey: "abc", includeDescendants: true } },
      1,
      25,
      "",
    );
    expect(query.importOperationKey).toBe("abc");
  });

  it("applies an explicit sort and a type filter on top of the collection", () => {
    const query = buildCollectionQuery({ kind: "smart", id: "largeFiles" }, 1, 25, "", {
      sortId: "name",
      mediaTypeAlias: "Image",
    });
    expect(query).toMatchObject({ smartCollection: "largeFiles", sortField: "name", sortDirection: "asc", mediaTypeAliases: ["Image"] });
    expect(buildCollectionQuery({ kind: "smart", id: "largeFiles" }, 1, 25, "", { sortId: "default" })).not.toHaveProperty("sortField");
  });

  it("computes page counts and ranges", () => {
    expect(pageCount(0, 25)).toBe(1);
    expect(pageCount(101, 25)).toBe(5);
    expect(describeRange(2, 25, 30)).toBe("26–30 of 30");
    expect(describeRange(1, 25, 0)).toBe("0 items");
  });

  it("gives every smart collection an empty state", () => {
    for (const collection of SMART_COLLECTIONS) {
      expect(collection.emptyTitle.length).toBeGreaterThan(0);
      expect(collection.emptyText.length).toBeGreaterThan(0);
    }
  });
});
