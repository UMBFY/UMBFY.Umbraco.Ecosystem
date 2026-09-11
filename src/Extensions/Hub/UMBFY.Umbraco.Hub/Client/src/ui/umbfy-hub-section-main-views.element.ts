import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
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
import "./umbfy-hub-section-brand.element.js";

type HubSectionViewManifest = ManifestSectionView & {
  meta: ManifestSectionView["meta"] & {
    label?: string;
    pathname?: string;
    icon?: string;
  };
};

/**
 * Hub-specific section main views: same Umbraco section-view routing, plus a
 * compact brand logo in the empty left header slot (next to Overview/Packages…).
 */
@customElement("umbfy-hub-section-main-views")
export class UmbfyHubSectionMainViewsElement extends UmbLitElement {
  @property({ type: String, attribute: "section-alias" })
  sectionAlias?: string;

  @state()
  private _views: HubSectionViewManifest[] = [];

  @state()
  private _routes: Array<Record<string, unknown>> = [];

  @state()
  private _routerPath?: string;

  @state()
  private _activePath?: string;

  @state()
  private _defaultView?: string;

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

  #getViewName(view: HubSectionViewManifest): string {
    return view.meta?.label ? this.localize.string(view.meta.label) : (view.name ?? view.alias);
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
      this._defaultView = routes[0].path;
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
    return this._routes.length > 0
      ? html`
          <umb-body-layout main-no-padding>
            <umbfy-hub-section-brand slot="header"></umbfy-hub-section-brand>
            ${this.#renderViews()}
            <umb-router-slot
              .routes=${this._routes}
              @init=${(event: CustomEvent & { target: { absoluteRouterPath?: string } }) => {
                this._routerPath = event.target.absoluteRouterPath;
              }}
              @change=${(event: CustomEvent & { target: { localActiveViewPath?: string } }) => {
                this._activePath = event.target.localActiveViewPath;
              }}>
            </umb-router-slot>
          </umb-body-layout>
        `
      : nothing;
  }

  #renderViews() {
    return this._views.length > 1
      ? html`
          <uui-tab-group slot="navigation" id="views">
            ${this._views.map((view) => {
              const viewName = this.#getViewName(view);
              const viewPath = this.#constructViewPath(view);
              const isActive =
                this._activePath === viewPath ||
                (this._defaultView === viewPath && this._activePath === "");
              return html`
                <uui-tab href="${this._routerPath}/${viewPath}" label="${viewName}" ?active=${isActive}>
                  <div slot="icon">
                    <umb-icon name=${view.meta.icon ?? "icon-document"}></umb-icon>
                  </div>
                  ${viewName}
                </uui-tab>
              `;
            })}
          </uui-tab-group>
        `
      : nothing;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        position: relative;
        display: flex;
        flex-direction: column;
        height: 100%;
      }

      #views {
        --uui-tab-divider: var(--uui-color-divider-standalone);
      }

      #views uui-tab:first-child {
        border-left: 1px solid var(--uui-color-divider-standalone);
      }

      div[slot="icon"] {
        position: relative;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-section-main-views": UmbfyHubSectionMainViewsElement;
  }
}

export default UmbfyHubSectionMainViewsElement;
