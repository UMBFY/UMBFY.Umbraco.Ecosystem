import { describe, expect, it } from "vitest";
import { appendAssignees, assigneesPath, userGroupsLabel } from "./assignee-picker.model.js";

const user = (key: string, ...userGroups: string[]) => ({ key, displayName: key, userGroups });

describe("assignee picker", () => {
  it("lists everyone without a search and keeps the field scope", () => {
    expect(assigneesPath("base", "", "  ")).toBe("base/assignees?take=25");
    expect(assigneesPath("base", "propertyAlias=title&culture=en-GB", " Ann & Co ", "k1"))
      .toBe("base/assignees?propertyAlias=title&culture=en-GB&take=25&search=Ann+%26+Co&after=k1");
  });
  it("shows every user group", () => {
    expect(userGroupsLabel(user("a", "Editors", "Translators"))).toBe("Editors, Translators");
    expect(userGroupsLabel(user("a"))).toBe("No user group");
  });
  it("does not repeat a user returned on two pages", () => {
    expect(appendAssignees([user("a"), user("b")], [user("b"), user("c")]).map(item => item.key)).toEqual(["a", "b", "c"]);
  });
});
