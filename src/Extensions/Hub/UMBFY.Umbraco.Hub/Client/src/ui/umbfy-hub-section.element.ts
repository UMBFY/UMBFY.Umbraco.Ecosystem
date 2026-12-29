import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import {
  css,
  html,
  nothing,
  customElement,
  state,
  repeat,
} from "@umbraco-cms/backoffice/external/lit";
import {
  createExtensionApi,
  createExtensionElement,
  UmbExtensionsElementInitializer,
  UmbExtensionsManifestInitializer,
} from "@umbraco-cms/backoffice/extension-api";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestDashboard } from "@umbraco-cms/backoffice/dashboard";
import type { ManifestSection, UmbSectionElement } from "@umbraco-cms/backoffice/section";
import { UmbDefaultSectionContext } from "@umbraco-cms/backoffice/section";
import type { ManifestSectionView } from "@umbraco-cms/backoffice/section";
import { UMB_MARK_ATTRIBUTE_NAME } from "@umbraco-cms/backoffice/const";
import { UMBFY_HUB_SECTION_ALIAS, UMBFY_SECTION_PATHNAME } from "../constants.js";
import { umbfyHostedPackages } from "../shell/hosted-packages.js";
import type { UmbfyHostedPackage } from "../shell/navigation.js";
import UmbfyHubSectionMainViewsElement from "./umbfy-hub-section-main-views.element.js";
import "./umbfy-hub-navigation.element.js";
import type { UmbfyNavigationGroup, UmbfyNavigationLink } from "./umbfy-hub-navigation.element.js";

/**
 * The UMBFY section: side navigation with a group per package on the left, the chosen page on the right. The Hub's own
 * pages are its section views; a package's pages are the package's own section element, with its own section context,
 * so its views and conditions work exactly as in a section of its own.
 */
@customElement("umbfy-hub-section")
export class UmbfyHubSectionElement extends UmbLitElement implements UmbSectionElement {
  #manifest?: ManifestSection;

  get manifest(): ManifestSection | undefined {
    return this.#manifest;
  }

  /** Umbraco sets this after creating the element; it decides whether the Hub's own pages are there. */
  set manifest(value: ManifestSection | undefined) {
    this.#manifest = value;
    this.#createRoutes();
  }

  @state()
  private _routes?: Array<Record<string, unknown>>;

  @state()
  private _sidebarApps?: Array<{ alias: string; component?: HTMLElement; manifest: { alias: string } }>;

  @state()
  private _splitPanelPosition = "300px";

  @state()
  private _packages: UmbfyHostedPackage[] = [];

  @state()
  private _hubViews: ManifestSectionView[] = [];

  #sectionRoutes: Array<Record<string, unknown>> = [];

  constructor() {
    super();

    new UmbExtensionsElementInitializer(
      this,
      umbExtensionsRegistry,
      "sectionSidebarApp",
      null,
      (sidebarApps) => {
        const oldValue = this._sidebarApps;
        sidebarApps.forEach((sidebarApp) => {
          sidebarApp.component?.setAttribute(
            UMB_MARK_ATTRIBUTE_NAME,
            "section-sidebar:" + sidebarApp.manifest.alias,
          );
        });
        this._sidebarApps = sidebarApps as typeof this._sidebarApps;
        this.requestUpdate("_sidebarApps", oldValue);
      },
    );

    this.#observeRoutes();

    new UmbExtensionsManifestInitializer(this, umbExtensionsRegistry, "sectionView", null, (views) => {
      this._hubViews = views.map((view) => view.manifest as ManifestSectionView);
    });

    this.observe(umbfyHostedPackages, (packages) => {
      this._packages = packages;
      this.#createRoutes();
    });

    const splitPanelPosition = localStorage.getItem("umb-split-panel-position");
    if (splitPanelPosition) {
      this._splitPanelPosition = splitPanelPosition;
    }
  }

  #observeRoutes(): void {
    new UmbExtensionsManifestInitializer(
      this,
      umbExtensionsRegistry,
      "sectionRoute",
      null,
      async (sectionRouteExtensions) => {
        const extensionsWithElement = sectionRouteExtensions.filter(
          (extension) => extension.manifest.element,
        );
        const extensionsWithoutElement = sectionRouteExtensions.filter(
          (extension) => !extension.manifest.element,
        );
        if (extensionsWithoutElement.length > 0) {
          throw new Error("sectionRoute extensions must have an element");
        }

        const routes = await Promise.all(
          extensionsWithElement.map(async (extensionController) => {
            const api = await createExtensionApi(this, extensionController.manifest);
            if (api) {
              (api as { manifest?: unknown }).manifest = extensionController.manifest;
            }

            return {
              path:
                (api as { getPath?: () => string } | null)?.getPath?.() ||
                (extensionController.manifest.meta as { path?: string } | undefined)?.path ||
                extensionController.manifest.alias.replace(/\./g, "-").toLowerCase(),
              component: () => createExtensionElement(extensionController.manifest),
              setup: (element: unknown, info: unknown) => {
                (api as { setup?: (element: unknown, info: unknown) => void } | null)?.setup?.(
                  element,
                  info,
                );
              },
            };
          }),
        );

        this.#sectionRoutes = routes;
        this.#createRoutes();
      },
      "umbRouteExtensionApisInitializer",
    );
  }

  #createRoutes(): void {
    const home = this.#hasHub
      ? {
          path: "**",
          component: UmbfyHubSectionMainViewsElement,
          setup: (element: UmbfyHubSectionMainViewsElement) => {
            element.sectionAlias = this.manifest?.alias;
          },
        }
      : this._packages[0] && { path: "**", redirectTo: this._packages[0].pathname };
    this._routes = [...this.#sectionRoutes, ...this._packages.flatMap((p) => this.#packageRoutes(p)), ...(home ? [home] : [])];
  }

  /** The Hub's own section also allows changing its settings, so someone without it only gets their packages. */
  get #hasHub(): boolean {
    return this.manifest?.alias === UMBFY_HUB_SECTION_ALIAS;
  }

  #packageRoutes(hosted: UmbfyHostedPackage): Array<Record<string, unknown>> {
    const { pathname, dashboards } = hosted;
    if (!dashboards) return [this.#sectionRoute(hosted)];
    const pages = Object.entries(dashboards);
    return [
      ...pages.map(([path, dashboard]) => ({ path: `${pathname}/${path}`, component: () => this.#createDashboard(dashboard) })),
      { path: pathname, redirectTo: `${pathname}/${pages[0][0]}` },
    ];
  }

  /** In the same layout as in Umbraco's sections, which is what scrolls. */
  async #createDashboard(manifest: ManifestDashboard): Promise<HTMLElement> {
    const element = (await createExtensionElement(manifest)) as (HTMLElement & { manifest?: ManifestDashboard }) | undefined;
    const layout = document.createElement("umb-body-layout");
    layout.toggleAttribute("main-no-padding", true);
    if (element) {
      element.manifest = manifest;
      // The layout takes the top padding off its direct child, and dashboards bring their own.
      const page = document.createElement("div");
      page.append(element);
      layout.append(page);
    }
    return layout;
  }

  /** The same steps as Umbraco's own section host. */
  #sectionRoute({ section, pathname }: UmbfyHostedPackage): Record<string, unknown> {
    return {
      path: pathname,
      component: () => createExtensionElement(section, "umb-section-default"),
      setup: async (element: UmbSectionElement & HTMLElement & { umbfyHosted?: boolean }) => {
        element.umbfyHosted = true;
        element.manifest = section;
        const api = await createExtensionApi(element as never, section, [], UmbDefaultSectionContext as never);
        if (api) (api as { manifest?: ManifestSection }).manifest = section;
      },
    };
  }

  #groups(): UmbfyNavigationGroup[] {
    const base = new URL(`section/${UMBFY_SECTION_PATHNAME}`, document.baseURI).pathname;
    const [home, ...account] = this.#hasHub
      ? this._hubViews.map(
          (view): UmbfyNavigationLink => ({
            label: view.meta.label ?? view.name,
            icon: view.meta.icon ?? "icon-document",
            href: `${base}/view/${view.meta.pathname}`,
          }),
        )
      : [];
    return [
      ...(home ? [{ id: "home", base, links: [home] }] : []),
      ...this._packages.map(({ id, navigation, pathname }) => ({
        id,
        label: navigation.meta.label,
        base: `${base}/${pathname}`,
        links: navigation.meta.items.map((item) => ({
          label: item.label,
          icon: item.icon,
          heading: item.heading,
          href: `${base}/${pathname}/${item.path}`,
        })),
      })),
      ...(account.length ? [{ id: "account", label: "#umbfyHub_navGroupAccount", base: `${base}/view`, links: account }] : []),
    ];
  }

  #onSplitPanelChange(event: CustomEvent & { detail: { position: string | number } }): void {
    const position = event.detail.position;
    localStorage.setItem("umb-split-panel-position", position.toString());
  }

  override render() {
    return html`
      <umb-split-panel
        lock="start"
        snap="300px"
        @position-changed=${this.#onSplitPanelChange}
        .position=${this._splitPanelPosition}>
        <umb-section-sidebar slot="start">
          <umbfy-hub-navigation .groups=${this.#groups()}></umbfy-hub-navigation>
          ${repeat(
            this._sidebarApps ?? [],
            (app) => app.alias,
            (app) => app.component,
          )}
        </umb-section-sidebar>
        <umb-section-main slot="end">
          ${this._routes && this._routes.length > 0
            ? html`<umb-router-slot id="router-slot" .routes=${this._routes}></umb-router-slot>`
            : nothing}
          <slot></slot>
        </umb-section-main>
      </umb-split-panel>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        flex: 1 1 auto;
        width: 100%;
        min-width: 0;
        height: 100%;
        display: flex;
      }

      /* The split panel must fill its flex parent, even when a hosted page is empty. */
      umb-split-panel {
        flex: 1 1 0;
        width: 100%;
        min-width: 0;
        --umb-split-panel-start-min-width: 200px;
        --umb-split-panel-start-max-width: 400px;
        --umb-split-panel-end-min-width: 600px;
        --umb-split-panel-slot-overflow: visible;
      }

      umb-section-main[slot="end"] {
        width: 100%;
        min-width: 0;
        display: flex;
        flex-direction: column;
        align-items: stretch;
      }

      #router-slot {
        display: block;
        flex: 1 1 auto;
        width: 100%;
        min-width: 0;
        align-self: stretch;
      }

      @media only screen and (min-width: 800px) {
        umb-split-panel {
          --umb-split-panel-initial-position: 300px;
        }
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-section": UmbfyHubSectionElement;
  }
}

export default UmbfyHubSectionElement;
export { UmbfyHubSectionElement as element };
