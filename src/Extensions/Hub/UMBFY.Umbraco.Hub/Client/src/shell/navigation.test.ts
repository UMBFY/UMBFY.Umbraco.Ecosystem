import { describe, expect, it } from "vitest";
import type { ManifestSection } from "@umbraco-cms/backoffice/section";
import { activeItem, carrierAlias, hostedPackages, movedAddress, type UmbfyPackageNavigationManifest } from "./navigation.js";

const section = (alias: string, pathname: string) => ({ type: "section", alias, name: alias, meta: { label: alias, pathname } }) as ManifestSection;
const navigation = (alias: string, weight: number): UmbfyPackageNavigationManifest => ({
  type: "umbfyPackageNavigation",
  alias: `${alias}.Navigation`,
  name: alias,
  weight,
  meta: {
    label: alias,
    section: alias,
    items: [
      { label: "Overview", icon: "icon-home", path: "view/overview" },
      { label: "Settings", icon: "icon-settings", path: "view/settings", requiresSection: "Umb.Section.Settings" },
    ],
  },
});

const HUB = "UMBFY.Hub.Section";
const sections = [section(HUB, "umbfy"), section("A.Section", "a"), section("B.Section", "b")];
const navigations = [navigation("A.Section", 10), navigation("B.Section", 20), navigation("Missing.Section", 30)];

describe("UMBFY section navigation", () => {
  it("shows a user only the packages their group may open, in order", () => {
    expect(hostedPackages(navigations, sections, ["A.Section", "B.Section"]).map((h) => h.section.alias)).toEqual(["B.Section", "A.Section"]);
    expect(hostedPackages(navigations, sections, ["A.Section"]).map((h) => h.section.alias)).toEqual(["A.Section"]);
    expect(hostedPackages(navigations, sections, [HUB])).toEqual([]);
  });

  it("leaves out items that need a section the user does not have", () => {
    const labels = (allowed: string[]) => hostedPackages(navigations, sections, allowed)[0].navigation.meta.items.map((i) => i.label);
    expect(labels(["A.Section"])).toEqual(["Overview"]);
    expect(labels(["A.Section", "Umb.Section.Settings"])).toEqual(["Overview", "Settings"]);
  });

  it("puts one item in the top bar: the Hub, or the first package without Hub access", () => {
    const all = ["A.Section", "B.Section"];
    expect(carrierAlias(hostedPackages(navigations, sections, [...all, HUB]), [...all, HUB])).toBe(HUB);
    expect(carrierAlias(hostedPackages(navigations, sections, all), all)).toBe("B.Section");
    expect(carrierAlias([], [])).toBeUndefined();
  });

  it("moves old addresses and leaves every other address alone", () => {
    const moved = (url: string) => movedAddress(new URL(url, "https://site.test"), ["a", "b"], "umbfy");
    expect(moved("/umbraco/section/a")).toBe("/umbraco/section/umbfy/a");
    expect(moved("/umbraco/section/a/view/settings?tab=ai#x")).toBe("/umbraco/section/umbfy/a/view/settings?tab=ai#x");
    expect(moved("/umbraco/section/umbfy/a/view/settings")).toBeUndefined();
    expect(moved("/umbraco/section/about")).toBeUndefined();
    expect(moved("/umbraco/section/content/workspace/document/edit/1/view/a")).toBeUndefined();
  });

  it("marks one item: the longest match, or the first item of a group's own address", () => {
    const groups = [
      { base: "/u/section/umbfy", hrefs: ["/u/section/umbfy/view/overview"] },
      { base: "/u/section/umbfy/a", hrefs: ["/u/section/umbfy/a/view/x", "/u/section/umbfy/a/view/x-2"] },
    ];
    expect(activeItem("/u/section/umbfy", groups)).toBe("/u/section/umbfy/view/overview");
    expect(activeItem("/u/section/umbfy/a/", groups)).toBe("/u/section/umbfy/a/view/x");
    expect(activeItem("/u/section/umbfy/a/view/x-2/deeper", groups)).toBe("/u/section/umbfy/a/view/x-2");
    expect(activeItem("/u/section/umbfy/a/view/other", groups)).toBeUndefined();
  });
});
