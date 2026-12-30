import type { ManifestDashboard } from "@umbraco-cms/backoffice/dashboard";
import type { ManifestSection } from "@umbraco-cms/backoffice/section";
import { UMBFY_HUB_SECTION_ALIAS } from "../constants.js";

/**
 * How a package joins the UMBFY section: it registers one manifest of this type next to its own `section`. The Hub
 * then shows the package as a group in the side navigation, renders the package's section element inside the UMBFY
 * section and takes the separate item out of the top bar. The package's section alias stays the permission in
 * Users › User groups. Packages copy this shape; they never import Hub code (ADR-0005).
 *
 * A package without a section, with dashboards in one of Umbraco's, gives `meta.pathname` and names the dashboard of
 * each item. The section those dashboards are in stays the permission.
 */
export const UMBFY_PACKAGE_NAVIGATION_TYPE = "umbfyPackageNavigation";

export interface UmbfyNavigationItem {
  /** Text or `#localization_key`. */
  label: string;
  icon: string;
  /** Address inside the package's section, e.g. `view/overview`. */
  path: string;
  /** Optional small heading above this item and the ones that follow with the same heading. */
  heading?: string;
  /** Only shown to users who may also open this section, e.g. `Umb.Section.Settings`. */
  requiresSection?: string;
  /** Optional registered package-owned custom element for contextual child navigation.
   * The Hub supplies base-path only while this item is active; the element owns access checks and lifecycle. */
  childrenElement?: string;
  /** Alias of the dashboard this item shows, for a package without a section of its own. */
  dashboard?: string;
}

export interface UmbfyPackageNavigationManifest {
  type: typeof UMBFY_PACKAGE_NAVIGATION_TYPE;
  alias: string;
  name: string;
  weight?: number;
  meta: {
    label: string;
    /** Alias of the package's own `section` manifest: the permission, the address and the content. With `pathname`: the
     * section its dashboards are in, which is only the permission. */
    section: string;
    /** Only for a package without a section of its own: its address inside the UMBFY section. */
    pathname?: string;
    items: UmbfyNavigationItem[];
  };
}

/** A package the current user may open inside the UMBFY section. */
export interface UmbfyHostedPackage {
  id: string;
  pathname: string;
  navigation: UmbfyPackageNavigationManifest;
  /** The package's own section, or the one its dashboards are in. */
  section: ManifestSection;
  /** By item path, for a package without a section of its own. */
  dashboards?: Record<string, ManifestDashboard>;
}

/** Packages this user may open, in display order. A section or dashboard that is not registered is left out. */
export function hostedPackages(
  navigations: UmbfyPackageNavigationManifest[],
  sections: ManifestSection[],
  dashboards: ManifestDashboard[],
  allowedSections: string[],
): UmbfyHostedPackage[] {
  const hosted: UmbfyHostedPackage[] = [];
  for (const navigation of [...navigations].sort((a, b) => (b.weight ?? 0) - (a.weight ?? 0))) {
    const { section: alias, pathname } = navigation.meta;
    const section = sections.find((s) => s.alias === alias);
    const id = pathname ? navigation.alias : alias;
    if (!section || !allowedSections.includes(alias) || hosted.some((h) => h.id === id)) continue;
    let items = navigation.meta.items.filter((i) => !i.requiresSection || allowedSections.includes(i.requiresSection));
    let pages: Record<string, ManifestDashboard> | undefined;
    if (pathname) {
      pages = {};
      for (const item of items) {
        const dashboard = dashboards.find((d) => d.alias === item.dashboard);
        if (dashboard) pages[item.path] = dashboard;
      }
      items = items.filter((i) => pages![i.path]);
      if (!items.length) continue;
    }
    hosted.push({
      id,
      pathname: pathname ?? section.meta.pathname,
      section,
      dashboards: pages,
      navigation: { ...navigation, meta: { ...navigation.meta, items } },
    });
  }
  return hosted;
}

/**
 * Which section stands in the top bar as "UMBFY". The Hub's own, or, for someone who may not open the Hub (its section
 * also allows changing its settings), the first package with a section they may open. Without either there is no UMBFY
 * item, and dashboards stay in the section they were made for.
 */
export function carrierAlias(hosted: UmbfyHostedPackage[], allowedSections: string[]): string | undefined {
  if (allowedSections.includes(UMBFY_HUB_SECTION_ALIAS)) return UMBFY_HUB_SECTION_ALIAS;
  return hosted.find((h) => !h.dashboards)?.section.alias;
}

/** Old address → new address, both as they stand after `/section/`. */
export function addressMoves(hosted: UmbfyHostedPackage[], umbfyPathname: string): Array<[from: string, to: string]> {
  return hosted.flatMap((h): Array<[string, string]> =>
    h.dashboards
      ? Object.entries(h.dashboards).map(([path, dashboard]) => [
          `${h.section.meta.pathname}/dashboard/${dashboard.meta.pathname}`,
          `${umbfyPathname}/${h.pathname}/${path}`,
        ])
      : [[h.pathname, `${umbfyPathname}/${h.pathname}`]],
  );
}

/** `/umbraco/section/content-studio/view/x?y#z` → `/umbraco/section/umbfy/content-studio/view/x?y#z`; else undefined. */
export function movedAddress(url: URL, moves: Array<[from: string, to: string]>): string | undefined {
  const match = /^(.*?\/section\/)(.+)$/.exec(url.pathname);
  if (!match) return undefined;
  const move = moves.find(([from]) => match[2] === from || match[2].startsWith(`${from}/`));
  return move && `${match[1]}${move[1]}${match[2].slice(move[0].length)}${url.search}${url.hash}`;
}

/** The address of the item the user is on: the longest match, or the first item on a group's own address. */
export function activeItem(location: string, groups: Array<{ base: string; hrefs: string[] }>): string | undefined {
  const here = location.replace(/\/+$/, "");
  const within = (href: string) => here === href || here.startsWith(`${href}/`);
  const best = groups
    .flatMap((g) => g.hrefs)
    .filter(within)
    .sort((a, b) => b.length - a.length)[0];
  return best ?? groups.find((g) => g.base === here)?.hrefs[0];
}
