import {
  css,
  html,
  nothing,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import {
  UmbExtensionsManifestInitializer,
  createExtensionElement,
} from "@umbraco-cms/backoffice/extension-api";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestSectionView } from "@umbraco-cms/backoffice/section";

type HubSectionViewManifest = ManifestSectionView & {
  meta: ManifestSectionView["meta"] & {
    label?: string;
    pathname?: string;
    icon?: string;
  };
};

/** The Hub's own pages. Their links are in the side navigation of the UMBFY section. */
@customElement("umbfy-hub-section-main-views")
export class UmbfyHubSectionMainViewsElement extends UmbLitElement {
  @property({ type: String, attribute: "section-alias" })
  sectionAlias?: string;

  @state()
  private _views: HubSectionViewManifest[] = [];

  @state()
  private _routes: Array<Record<string, unknown>> = [];


  constructor() {
    super();
    new UmbExtensionsManifestInitializer(this, umbExtensionsRegistry, "sectionView", null, (views) => {
      this._views = views.map((view) => view.manifest as HubSectionViewManifest);
      void this.#createRoutes();
    });
  }

  #constructViewPath(manifest: HubSectionViewManifest): string {
    const viewName = manifest.meta.label ?? manifest.name ?? manifest.alias;
    const pathname = manifest.meta.pathname ?? this.#pathFolderName(viewName);
    return `view/${pathname}`;
  }

  #pathFolderName(value: string): string {
    return value
      .replace(/#/g, "")
      .replace(/[^a-zA-Z0-9]+/g, "-")
      .replace(/^-|-$/g, "")
      .toLowerCase();
  }

  async #createRoutes(): Promise<void> {
    const viewRoutes = this._views.map((manifest) => {
      const path = this.#constructViewPath(manifest);
      return {
        path,
        component: () => createExtensionElement(manifest),
        setup: (component: HTMLElement & { manifest?: HubSectionViewManifest }) => {
          if (component) {
            component.manifest = manifest;
          }
        },
      };
    });

    const routes: Array<{
      path: string;
      component: unknown;
      setup?: (component: never, info?: unknown) => void;
    }> = [...viewRoutes];

    if (routes.length > 0) {
      routes.push({
        ...routes[0],
        path: "",
      });
      routes.push({
        path: "**",
        component: async () => (await import("@umbraco-cms/backoffice/router")).UmbRouteNotFoundElement,
      });
    }

    this._routes = routes;
  }

  override render() {
    return this._routes.length > 0 ? html`<umb-router-slot .routes=${this._routes}></umb-router-slot>` : nothing;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      overflow: auto;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-section-main-views": UmbfyHubSectionMainViewsElement;
  }
}

export default UmbfyHubSectionMainViewsElement;
