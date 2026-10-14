import { describe, expect, it } from "vitest";
import { choice, phoneView, toggle, toPreview } from "./layout-preview.js";

const H = "a1000001-6667-4000-8000-0000000000";
const F = "a1000001-6666-4000-8000-0000000000";

/** A Header Layout as the backoffice holds it: one top bar and a floating main bar. */
function headerValue() {
  return {
    layout: {
      "Umbraco.BlockGrid": [
        { contentKey: "r1", settingsKey: "s1", areas: [
          { key: `${H}20`, items: [{ contentKey: "t1", settingsKey: "ts1" }] },
          { key: `${H}22`, items: [{ contentKey: "l1" }] },
        ] },
        { contentKey: "r2", settingsKey: "s2", areas: [
          { key: `${H}20`, items: [{ contentKey: "logo" }] },
          { key: `${H}21`, items: [{ contentKey: "menu" }] },
          { key: `${H}22`, items: [{ contentKey: "btn" }, { contentKey: "own" }] },
        ] },
      ],
    },
    contentData: [
      { key: "r1", contentTypeKey: `${H}10`, values: [{ alias: "internalName", value: "Announcement" }] },
      { key: "r2", contentTypeKey: `${H}10`, values: [] },
      { key: "t1", contentTypeKey: `${H}36`, values: [{ alias: "text", value: "New: <b>automations</b> that write themselves." }] },
      { key: "l1", contentTypeKey: `${H}32`, values: [{ alias: "links", value: [{ name: "Docs" }, { name: "Log in" }] }] },
      { key: "logo", contentTypeKey: `${H}30`, values: [] },
      { key: "menu", contentTypeKey: `${H}31`, values: [] },
      { key: "btn", contentTypeKey: `${H}33`, values: [{ alias: "buttons", value: { contentData: [{}, {}] } }] },
      { key: "own", contentTypeKey: "0b5c0000-0000-4000-8000-000000000001", values: [] },
    ],
    settingsData: [
      { key: "s1", values: [{ alias: "height", value: ["compact"] }, { alias: "background", value: { kind: "semantic", colorTokenId: "color.surface.inverse" } }] },
      { key: "s2", values: [{ alias: "shape", value: '["floating"]' }] },
      { key: "ts1", values: [{ alias: "inPhoneMenu", value: false }] },
    ],
  };
}

describe("layout preview", () => {
  it("reads rows, zones and blocks of a Header Layout", () => {
    const rows = toPreview(headerValue(), "header");
    expect(rows).toHaveLength(2);
    expect(rows[0]).toMatchObject({ name: "Announcement", height: "compact", tinted: true, dark: true, floating: false });
    expect(rows[0].zones.map((z) => z.items.map((i) => i.label))).toEqual([["Text"], [], ["Links"]]);
    expect(rows[0].zones[0].items[0].detail).toBe("New: automations that write themselves.");
    expect(rows[0].zones[2].items[0].detail).toBe("2 links");
    expect(rows[1].floating).toBe(true);
    expect(rows[1].zones.map((z) => z.items.map((i) => i.type))).toEqual([["logo"], ["menu"], ["buttons", "custom"]]);
    expect(rows[1].zones[2].items[0].detail).toBe("2 buttons");
    expect(rows[1].zones[1].items[0].detail).toBe("Website menu");
  });

  it("labels Search and Language Switcher blocks (SK-08.9)", () => {
    const value = {
      layout: { "Umbraco.BlockGrid": [{ contentKey: "r", areas: [{ key: `${H}22`, items: [{ contentKey: "s" }, { contentKey: "n" }, { contentKey: "l" }] }] }] },
      contentData: [
        { key: "r", contentTypeKey: `${H}10`, values: [] },
        { key: "s", contentTypeKey: `${H}37`, values: [{ alias: "resultsPage", value: "umb://document/1" }, { alias: "style", value: ["button"] }] },
        { key: "n", contentTypeKey: `${H}37`, values: [] },
        { key: "l", contentTypeKey: `${H}38`, values: [{ alias: "style", value: '["menu"]' }] },
      ],
    };
    const items = toPreview(value, "header")[0].zones[2].items;
    expect(items.map((i) => [i.type, i.label, i.detail])).toEqual([
      ["search", "Search", "Search button"],
      ["search", "Search", "No results page"],
      ["languages", "Languages", "Dropdown"],
    ]);
  });

  it("works from the stored JSON string too, and ignores what is not a layout", () => {
    expect(toPreview(JSON.stringify(headerValue()), "header")).toHaveLength(2);
    for (const nothing of [null, undefined, "", "{}", "not json", { layout: {} }, []]) {
      expect(toPreview(nothing, "header")).toEqual([]);
    }
    // Footer rows are not header rows.
    expect(toPreview(headerValue(), "footer")).toEqual([]);
  });

  it("shows on phones what stays in the bar and what moves into the phone menu", () => {
    const { rows, menu } = phoneView(toPreview(headerValue(), "header"));
    // The announcement stays (Move into the Phone Menu off); the top-bar links move.
    expect(rows[0].zones.flatMap((z) => z.items.map((i) => i.label))).toEqual(["Text"]);
    expect(rows[1].zones.flatMap((z) => z.items.map((i) => i.label))).toEqual(["Logo", "☰ Menu"]);
    expect(menu.map((i) => i.label)).toEqual(["Menu", "Links", "Buttons", "Custom block"]);
  });

  it("hides a phone row that has nothing left in the bar", () => {
    const value = headerValue();
    value.settingsData[2] = { key: "ts1", values: [{ alias: "inPhoneMenu", value: "1" }] };
    const { rows } = phoneView(toPreview(value, "header"));
    expect(rows).toHaveLength(1);
  });

  it("reads Footer columns, widths and hidden blocks", () => {
    const value = {
      layout: { "Umbraco.BlockGrid": [{ contentKey: "r", settingsKey: "s", areas: [
        { key: `${F}20`, items: [{ contentKey: "b" }] },
        { key: `${F}22`, items: [{ contentKey: "l", settingsKey: "ls" }, { contentKey: "n" }] },
      ] }] },
      contentData: [
        { key: "r", contentTypeKey: `${F}10`, values: [] },
        { key: "b", contentTypeKey: `${F}30`, values: [] },
        { key: "l", contentTypeKey: `${F}31`, values: [{ alias: "title", value: "Company" }] },
        { key: "n", contentTypeKey: "a1000001-0008-4000-8000-000000000022", values: [] },
      ],
      settingsData: [
        { key: "s", values: [{ alias: "columnWidths", value: ["wide-first"] }] },
        { key: "ls", values: [{ alias: "hideBlock", value: true }, { alias: "responsive", value: { responsive: { mobile: { visibility: "hidden" } } } }] },
      ],
    };
    const [row] = toPreview(value, "footer");
    expect(row.widths).toBe("wide-first");
    // Empty columns are left out, as on the website.
    expect(row.zones.map((z) => z.alias)).toEqual(["column1", "column3"]);
    expect(row.zones[1].items.map((i) => [i.label, i.detail, i.hidden, i.hiddenOn])).toEqual([
      ["Links", "Company", true, ["phone"]],
      ["Newsletter", undefined, false, []],
    ]);
    expect(row.zones[1].items.every((i) => !i.inPhoneMenu)).toBe(true);
  });

  it("reads dropdown and toggle values in every stored shape", () => {
    expect([choice(["tall"]), choice('["tall"]'), choice("tall"), choice([]), choice(null)]).toEqual(["tall", "tall", "tall", undefined, undefined]);
    expect([toggle(true, false), toggle("1", false), toggle(0, true), toggle("false", true), toggle(undefined, true)]).toEqual([true, true, false, false, true]);
  });
});
