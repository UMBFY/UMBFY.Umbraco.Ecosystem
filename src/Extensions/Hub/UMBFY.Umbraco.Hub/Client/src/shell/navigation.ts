import type { ManifestSection } from "@umbraco-cms/backoffice/section";
import { UMBFY_HUB_SECTION_ALIAS } from "../constants.js";

/**
 * How a package joins the UMBFY section: it registers one manifest of this type next to its own `section`. The Hub
 * then shows the package as a group in the side navigation, renders the package's section element inside the UMBFY
 * section and takes the separate item out of the top bar. The package's section alias stays the permission in
 * Users › User groups. Packages copy this shape; they never import Hub code (ADR-0005).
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
}

export interface UmbfyPackageNavigationManifest {
  type: typeof UMBFY_PACKAGE_NAVIGATION_TYPE;
  alias: string;
  name: string;
  weight?: number;
  meta: {
    label: string;
    /** Alias of the package's own `section` manifest: the permission, the address and the content. */
    section: string;
    items: UmbfyNavigationItem[];
  };
}

/** A package the current user may open inside the UMBFY section. */
export interface UmbfyHostedPackage {
  navigation: UmbfyPackageNavigationManifest;
  section: ManifestSection;
}

/** Packages this user may open, in display order. A navigation whose section is not registered is ignored. */
export function hostedPackages(
  navigations: UmbfyPackageNavigationManifest[],
  sections: ManifestSection[],
  allowedSections: string[],
): UmbfyHostedPackage[] {
  const hosted: UmbfyHostedPackage[] = [];
  for (const navigation of [...navigations].sort((a, b) => (b.weight ?? 0) - (a.weight ?? 0))) {
    const alias = navigation.meta.section;
    const section = sections.find((s) => s.alias === alias);
    if (!section || !allowedSections.includes(alias) || hosted.some((h) => h.section.alias === alias)) continue;
    hosted.push({
      section,
      navigation: {
        ...navigation,
        meta: {
          ...navigation.meta,
          items: navigation.meta.items.filter((i) => !i.requiresSection || allowedSections.includes(i.requiresSection)),
        },
      },
    });
  }
  return hosted;
}

/**
 * Which section stands in the top bar as "UMBFY". The Hub's own, or, for someone who may not open the Hub (its section
 * also allows changing its settings), the first package they may open.
 */
export function carrierAlias(hosted: UmbfyHostedPackage[], allowedSections: string[]): string | undefined {
  return allowedSections.includes(UMBFY_HUB_SECTION_ALIAS) ? UMBFY_HUB_SECTION_ALIAS : hosted[0]?.section.alias;
}

/** `/umbraco/section/content-studio/view/x?y#z` → `/umbraco/section/umbfy/content-studio/view/x?y#z`; else undefined. */
export function movedAddress(url: URL, pathnames: Iterable<string>, umbfyPathname: string): string | undefined {
  const match = /^(.*?\/section\/)([^/]+)(\/.*)?$/.exec(url.pathname);
  if (!match || ![...pathnames].includes(match[2])) return undefined;
  return `${match[1]}${umbfyPathname}/${match[2]}${match[3] ?? ""}${url.search}${url.hash}`;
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
