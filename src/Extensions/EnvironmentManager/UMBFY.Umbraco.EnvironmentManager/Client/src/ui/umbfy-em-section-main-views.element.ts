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
import {
  UMBFY_EM_PRIMARY_NAV_ALIASES,
  UMBFY_EM_SECTION_PATH,
} from "../constants.js";
import { UMBFY_EM_ICON_SRC, UMBFY_EM_PACKAGE_VERSION } from "../constants.js";

type EmSectionViewManifest = ManifestSectionView & {
  meta: ManifestSectionView["meta"] & {
    label?: string;
    pathname?: string;
    icon?: string;
  };
};

/**
 * Routes all Environment Manager sectionViews (including legacy pathnames) but
 * renders only the four primary operational tabs in the navigation strip.
 */
@customElement("umbfy-em-section-main-views")
export class UmbfyEmSectionMainViewsElement extends UmbLitElement {
  @property({ type: String, attribute: "section-alias" })
  sectionAlias?: string;

  @state()
  private _views: EmSectionViewManifest[] = [];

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
      const forSection = views
        .map((view) => view.manifest as EmSectionViewManifest)
        .filter((manifest) => {
          const conditions = (manifest as { conditions?: Array<{ match?: string }> }).conditions;
          if (!conditions?.length || !this.sectionAlias) {
            return true;
          }
          return conditions.some((c) => !c.match || c.match === this.sectionAlias);
        })
        .sort((a, b) => (b.weight ?? 0) - (a.weight ?? 0));
      this._views = forSection;
      void this.#createRoutes();
    });
  }

  #constructViewPath(manifest: EmSectionViewManifest): string {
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

  #getViewName(view: EmSectionViewManifest): string {
    return view.meta?.label ? this.localize.string(view.meta.label) : (view.name ?? view.alias);
  }

  #isPrimary(view: EmSectionViewManifest): boolean {
    return (UMBFY_EM_PRIMARY_NAV_ALIASES as readonly string[]).includes(view.alias);
  }

  async #createRoutes(): Promise<void> {
    const viewRoutes = this._views.map((manifest) => {
      const path = this.#constructViewPath(manifest);
      return {
        path,
        component: () => createExtensionElement(manifest),
        setup: (component: HTMLElement & { manifest?: EmSectionViewManifest }) => {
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
      const overview = routes.find((r) => r.path === "view/overview") ?? routes[0];
      this._defaultView = overview.path;
      routes.push({
        ...overview,
        path: "",
      });
      routes.push({
        path: "**",
        component: async () => (await import("@umbraco-cms/backoffice/router")).UmbRouteNotFoundElement,
      });
    }

    this._routes = routes;
  }

  #settingsHref(): string {
    return `${this._routerPath ?? UMBFY_EM_SECTION_PATH}/view/settings`;
  }

  #isSettingsActive(): boolean {
    return (this._activePath ?? "").includes("view/settings");
  }

  override render() {
    const primary = this._views.filter((v) => this.#isPrimary(v));
    return this._routes.length > 0
      ? html`
          <umb-body-layout main-no-padding>
            <div slot="header" class="brand-slot">
              <img src=${UMBFY_EM_ICON_SRC} width="22" height="22" alt="" aria-hidden="true" />
              <span class="brand-label">Environment Manager</span>
              <span class="version">v${UMBFY_EM_PACKAGE_VERSION}</span>
            </div>
            ${this.#renderViews(primary)}
            <umb-router-slot
              .routes=${this._routes}
              @init=${(event: CustomEvent & { target: { absoluteRouterPath?: string } }) => {
                this._routerPath = event.target.absoluteRouterPath;
              }}
              @change=${(event: CustomEvent & { target: { localActiveViewPath?: string } }) => {
                this._activePath = event.target.localActiveViewPath;
              }}
            >
            </umb-router-slot>
          </umb-body-layout>
        `
      : nothing;
  }

  #renderViews(views: EmSectionViewManifest[]) {
    return views.length > 0
      ? html`
          <div slot="navigation" class="nav-row" data-testid="em-primary-nav">
            <uui-tab-group id="views">
              ${views.map((view) => {
                const viewName = this.#getViewName(view);
                const viewPath = this.#constructViewPath(view);
                const onSnapshots =
                  (this._activePath ?? "").includes("view/snapshots") &&
                  viewPath === "view/environments";
                const isActive =
                  this._activePath === viewPath ||
                  onSnapshots ||
                  (this._defaultView === viewPath && this._activePath === "");
                return html`
                  <uui-tab href="${this._routerPath}/${viewPath}" label=${viewName} ?active=${isActive}>
                    <div slot="icon">
                      <umb-icon name=${view.meta.icon ?? "icon-document"}></umb-icon>
                    </div>
                    ${viewName}
                  </uui-tab>
                `;
              })}
            </uui-tab-group>
            <a
              class="settings-link ${this.#isSettingsActive() ? "active" : ""}"
              href=${this.#settingsHref()}
              title=${this.localize.term("environmentManager_navSettings")}
              aria-label=${this.localize.term("environmentManager_navSettings")}
            >
              <umb-icon name="icon-settings"></umb-icon>
            </a>
          </div>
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

      .brand-slot {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        min-width: 0;
      }

      .brand-slot img {
        border-radius: var(--uui-border-radius);
      }

      .brand-label {
        font-weight: 650;
        font-size: var(--uui-type-small-size);
        white-space: nowrap;
      }

      .version {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        font-family: var(--uui-font-family-monospace, monospace);
      }

      .nav-row {
        display: flex;
        align-items: stretch;
        gap: var(--uui-size-space-2);
        min-width: 0;
        width: 100%;
      }

      #views {
        --uui-tab-divider: var(--uui-color-divider-standalone);
        flex: 1 1 auto;
        min-width: 0;
      }

      #views uui-tab:first-child {
        border-left: 1px solid var(--uui-color-divider-standalone);
      }

      .settings-link {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        align-self: stretch;
        width: auto;
        min-width: 2.75rem;
        padding: 0 var(--uui-size-space-3);
        margin-left: var(--uui-size-space-2);
        border: none;
        border-left: 1px solid var(--uui-color-divider-standalone);
        border-radius: 0;
        color: var(--uui-color-text-alt);
        text-decoration: none;
        flex: 0 0 auto;
      }

      .settings-link:hover,
      .settings-link:focus-visible {
        color: var(--uui-color-interactive);
        background: color-mix(in srgb, var(--uui-color-border) 28%, transparent);
        outline: none;
      }

      .settings-link.active {
        color: var(--uui-color-current, var(--uui-color-interactive));
        box-shadow: inset 0 -2px 0 var(--uui-color-current, currentColor);
      }

      .settings-link umb-icon {
        font-size: 1.15rem;
      }

      div[slot="icon"] {
        position: relative;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-section-main-views": UmbfyEmSectionMainViewsElement;
  }
}

export default UmbfyEmSectionMainViewsElement;
