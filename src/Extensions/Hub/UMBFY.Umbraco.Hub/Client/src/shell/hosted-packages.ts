import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { UmbBackofficeExtensionRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbArrayState } from "@umbraco-cms/backoffice/observable-api";
import type { ManifestSection } from "@umbraco-cms/backoffice/section";
import { UMBFY_HUB_SECTION_ALIAS, UMBFY_SECTION_PATHNAME } from "../constants.js";
import {
  UMBFY_PACKAGE_NAVIGATION_TYPE,
  carrierAlias,
  hostedPackages,
  movedAddress,
  type UmbfyHostedPackage,
  type UmbfyPackageNavigationManifest,
} from "./navigation.js";

/** Never permitted: keeps a package's section as a permission in user groups without an item in the top bar. */
export const UMBFY_IN_UMBFY_SECTION_CONDITION = "UMBFY.Condition.ShownInUmbfySection";

const hosted = new UmbArrayState<UmbfyHostedPackage>([], (h) => h.section.alias);

/** The packages the current user may open inside the UMBFY section. */
export const umbfyHostedPackages = hosted.asObservable();

/**
 * Brings the packages into the UMBFY section for the current user: one item in the top bar, whatever they may open,
 * and every old address of a package leads to its new one.
 */
export class UmbfyHostedPackagesController extends UmbControllerBase {
  #registry: UmbBackofficeExtensionRegistry;
  #navigations: UmbfyPackageNavigationManifest[] = [];
  #sections: ManifestSection[] = [];
  #allowed?: string[];
  /** As the package registered them. The one that stands in for the Hub is replaced in the registry. */
  #originals = new Map<string, ManifestSection>();
  #hidden = new Set<string>();
  #carrier?: string;

  constructor(host: UmbControllerHost, registry: UmbBackofficeExtensionRegistry) {
    super(host);
    this.#registry = registry;
    // The registry only types Umbraco's own extension types.
    this.observe(registry.byType(UMBFY_PACKAGE_NAVIGATION_TYPE as "section"), (manifests) => {
      this.#navigations = manifests as unknown as UmbfyPackageNavigationManifest[];
      this.#update();
    });
    this.observe(registry.byType("section"), (sections) => {
      this.#sections = sections as ManifestSection[];
      this.#update();
    });
    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
      this.observe(
        context?.allowedSections,
        (allowed) => {
          if (!allowed) return;
          this.#allowed = allowed;
          this.#update();
        },
        "umbfyAllowedSections",
      );
    });
    window.addEventListener("willchangestate", this.#onNavigate);
  }

  override destroy(): void {
    window.removeEventListener("willchangestate", this.#onNavigate);
    super.destroy();
  }

  #updating = false;

  #update(): void {
    // Changing the registry below reports back here.
    if (!this.#allowed || this.#updating) return;
    this.#updating = true;
    try {
      const sections = this.#sections.map((s) => this.#originals.get(s.alias) ?? s);
      const packages = hostedPackages(this.#navigations, sections, this.#allowed);
      for (const { section } of packages) this.#originals.set(section.alias, section);
      this.#carrier ??= carrierAlias(packages, this.#allowed);
      hosted.setValue(packages);
      this.#redirectCurrentAddress();
      for (const { section } of packages) {
        if (section.alias === this.#carrier) this.#carry(section);
        else this.#hide(section.alias);
      }
    } finally {
      this.#updating = false;
    }
  }

  #hide(alias: string): void {
    if (this.#hidden.has(alias)) return;
    this.#hidden.add(alias);
    this.#registry.appendCondition(alias, { alias: UMBFY_IN_UMBFY_SECTION_CONDITION } as never);
  }

  /** This user may not open the Hub: their first package gives the UMBFY section its place in the top bar. */
  #carry(section: ManifestSection): void {
    const hub = this.#sections.find((s) => s.alias === UMBFY_HUB_SECTION_ALIAS);
    const current = this.#sections.find((s) => s.alias === section.alias);
    if (!hub || !current || current.meta.pathname === UMBFY_SECTION_PATHNAME) return;
    this.#registry.unregister(section.alias);
    this.#registry.register({ ...section, element: hub.element, weight: hub.weight, meta: { ...hub.meta } } as never);
  }

  #movedAddress(url: string | URL | null | undefined): string | undefined {
    if (!url) return undefined;
    const target = new URL(String(url), document.baseURI);
    if (target.origin !== window.location.origin) return undefined;
    return movedAddress(target, hosted.getValue().map((h) => h.section.meta.pathname), UMBFY_SECTION_PATHNAME);
  }

  #redirectCurrentAddress(): void {
    const moved = this.#movedAddress(window.location.href);
    if (moved) window.history.replaceState(window.history.state, "", moved);
  }

  /** Umbraco's router announces a navigation before it happens, so an old address never flashes "not found". */
  #onNavigate = (event: Event): void => {
    const { url, eventName } = (event as CustomEvent<{ url?: string | URL | null; eventName?: string }>).detail ?? {};
    const moved = this.#movedAddress(url);
    if (!moved) return;
    event.preventDefault();
    if (eventName === "popstate") window.history.replaceState(null, "", moved);
    else window.history.pushState(null, "", moved);
  };
}
