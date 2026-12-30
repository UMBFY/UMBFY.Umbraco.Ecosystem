import { describe, expect, it } from "vitest";
import type { ManifestDashboard } from "@umbraco-cms/backoffice/dashboard";
import type { ManifestSection } from "@umbraco-cms/backoffice/section";
import { activeItem, addressMoves, carrierAlias, hostedPackages, movedAddress, type UmbfyPackageNavigationManifest } from "./navigation.js";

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
    expect(hostedPackages(navigations, sections, [], ["A.Section", "B.Section"]).map((h) => h.section.alias)).toEqual(["B.Section", "A.Section"]);
    expect(hostedPackages(navigations, sections, [], ["A.Section"]).map((h) => h.section.alias)).toEqual(["A.Section"]);
    expect(hostedPackages(navigations, sections, [], [HUB])).toEqual([]);
  });

  it("leaves out items that need a section the user does not have", () => {
    const labels = (allowed: string[]) => hostedPackages(navigations, sections, [], allowed)[0].navigation.meta.items.map((i) => i.label);
    expect(labels(["A.Section"])).toEqual(["Overview"]);
    expect(labels(["A.Section", "Umb.Section.Settings"])).toEqual(["Overview", "Settings"]);
  });

  it("keeps child navigation opt-in and gated by the parent section", () => {
    const packageNav = navigation("A.Section", 10);
    packageNav.meta.items[1].childrenElement = "umbfy-a-child-navigation";
    const granted = hostedPackages([packageNav], sections, [], ["A.Section", "Umb.Section.Settings"]);
    expect(granted[0].navigation.meta.items[1].childrenElement).toBe("umbfy-a-child-navigation");
    expect(hostedPackages([packageNav], sections, [], ["A.Section"])[0].navigation.meta.items).toHaveLength(1);
    expect(hostedPackages([packageNav], sections, [], ["Umb.Section.Settings"])).toEqual([]);
  });

  it("puts one item in the top bar: the Hub, or the first package without Hub access", () => {
    const all = ["A.Section", "B.Section"];
    expect(carrierAlias(hostedPackages(navigations, sections, [], [...all, HUB]), [...all, HUB])).toBe(HUB);
    expect(carrierAlias(hostedPackages(navigations, sections, [], all), all)).toBe("B.Section");
    expect(carrierAlias([], [])).toBeUndefined();
  });

  it("moves old addresses and leaves every other address alone", () => {
    const moved = (url: string) => movedAddress(new URL(url, "https://site.test"), [["a", "umbfy/a"], ["b", "umbfy/b"]]);
    expect(moved("/umbraco/section/a")).toBe("/umbraco/section/umbfy/a");
    expect(moved("/umbraco/section/a/view/settings?tab=ai#x")).toBe("/umbraco/section/umbfy/a/view/settings?tab=ai#x");
    expect(moved("/umbraco/section/umbfy/a/view/settings")).toBeUndefined();
    expect(moved("/umbraco/section/about")).toBeUndefined();
    expect(moved("/umbraco/section/content/workspace/document/edit/1/view/a")).toBeUndefined();
  });

  describe("a package with dashboards in one of Umbraco's sections", () => {
    const CONTENT = "Umb.Section.Content";
    const dashboard = (alias: string, pathname: string) => ({ type: "dashboard", alias, name: alias, meta: { label: alias, pathname } }) as ManifestDashboard;
    const kit: UmbfyPackageNavigationManifest = {
      type: "umbfyPackageNavigation",
      alias: "Kit.Navigation",
      name: "Kit",
      weight: 50,
      meta: {
        label: "Kit",
        section: CONTENT,
        pathname: "kit",
        items: [
          { label: "Sites", icon: "icon-home", path: "sites", dashboard: "Kit.Sites" },
          { label: "Gone", icon: "icon-home", path: "gone", dashboard: "Kit.Gone" },
        ],
      },
    };
    const hosted = (allowed: string[], dashboards = [dashboard("Kit.Sites", "starter-sites")]) =>
      hostedPackages([...navigations, kit], [...sections, section(CONTENT, "content")], dashboards, allowed);

    it("shows its registered dashboards to people with that section", () => {
      const [first] = hosted([CONTENT, "A.Section"]);
      expect(first.pathname).toBe("kit");
      expect(first.navigation.meta.items.map((i) => i.path)).toEqual(["sites"]);
      expect(hosted(["A.Section"]).map((h) => h.pathname)).toEqual(["a"]);
      expect(hosted([CONTENT], [])).toEqual([]);
    });

    it("never takes the place of Umbraco's section in the top bar", () => {
      expect(carrierAlias(hosted([CONTENT]), [CONTENT])).toBeUndefined();
      expect(carrierAlias(hosted([CONTENT, "A.Section"]), [CONTENT, "A.Section"])).toBe("A.Section");
    });

    it("moves only the dashboard's address, not the section's", () => {
      const moves = addressMoves(hosted([CONTENT, "A.Section"]), "umbfy");
      const moved = (path: string) => movedAddress(new URL(path, "https://site.test"), moves);
      expect(moved("/umbraco/section/content/dashboard/starter-sites?x=1")).toBe("/umbraco/section/umbfy/kit/sites?x=1");
      expect(moved("/umbraco/section/content/dashboard/starter-sites-2")).toBeUndefined();
      expect(moved("/umbraco/section/content")).toBeUndefined();
      expect(moved("/umbraco/section/a/view/x")).toBe("/umbraco/section/umbfy/a/view/x");
    });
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
