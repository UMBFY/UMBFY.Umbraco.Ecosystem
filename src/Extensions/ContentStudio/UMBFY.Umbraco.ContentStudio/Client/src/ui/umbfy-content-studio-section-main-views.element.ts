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
  CONTENT_STUDIO_NAV_GROUP_LABELS,
  CONTENT_STUDIO_NAV_ITEMS,
  CONTENT_STUDIO_SECTION_PATH,
  type ContentStudioNavGroup,
  type ContentStudioNavItem,
} from "../constants.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type StudioSnapshot,
} from "../context/content-studio-studio.context.js";
import "./content-studio-studio-toolbar.element.js";

type StudioSectionViewManifest = ManifestSectionView & {
  meta: ManifestSectionView["meta"] & {
    label?: string;
    pathname?: string;
    icon?: string;
  };
};

const GROUP_ORDER: ContentStudioNavGroup[] = ["write", "website", "manage"];

/**
 * Studio shell main views: grouped sidebar navigation + deep-linkable sectionViews.
 * Site/culture selection lives in the shared toolbar and Studio context.
 */
@customElement("umbfy-content-studio-section-main-views")
export class UmbfyContentStudioSectionMainViewsElement extends UmbLitElement {
  @property({ type: String, attribute: "section-alias" })
  sectionAlias?: string;

  /** The UMBFY section around it has the navigation. */
  @property({ type: Boolean, reflect: true })
  hosted = false;

  @state()
  private _views: StudioSectionViewManifest[] = [];

  @state()
  private _routes: Array<Record<string, unknown>> = [];

  @state()
  private _routerPath?: string;

  @state()
  private _activePath?: string;

  @state()
  private _defaultView?: string;

  @state()
  private _snapshot?: StudioSnapshot;

  constructor() {
    super();

    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
      });
    });

    new UmbExtensionsManifestInitializer(this, umbExtensionsRegistry, "sectionView", null, (views) => {
      const forSection = views
        .map((view) => view.manifest as StudioSectionViewManifest)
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

  #constructViewPath(manifest: StudioSectionViewManifest): string {
    const pathname = manifest.meta.pathname ?? this.#pathFolderName(manifest.name ?? manifest.alias);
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
        setup: (component: HTMLElement & { manifest?: StudioSectionViewManifest }) => {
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

  #navHref(item: ContentStudioNavItem): string {
    return `${this._routerPath ?? CONTENT_STUDIO_SECTION_PATH}/view/${item.pathname}`;
  }

  #isActive(item: ContentStudioNavItem): boolean {
    const path = `view/${item.pathname}`;
    return (
      this._activePath === path ||
      (this._defaultView === path && (this._activePath === "" || this._activePath === undefined))
    );
  }

  #renderNavGroup(group: ContentStudioNavGroup) {
    const items = CONTENT_STUDIO_NAV_ITEMS.filter((item) => item.group === group);
    if (items.length === 0) return nothing;

    return html`
      <div class="nav-group" role="group" aria-label=${this.localize.term(CONTENT_STUDIO_NAV_GROUP_LABELS[group])}>
        <div class="nav-group-label">${this.localize.term(CONTENT_STUDIO_NAV_GROUP_LABELS[group])}</div>
        <nav class="nav-list">
          ${items.map((item) => {
            const active = this.#isActive(item);
            return html`
              <a
                class="nav-item ${active ? "active" : ""}"
                href=${this.#navHref(item)}
                aria-current=${active ? "page" : "false"}
              >
                <umb-icon name=${item.icon}></umb-icon>
                <span>${this.localize.term(item.labelKey)}</span>
              </a>
            `;
          })}
        </nav>
      </div>
    `;
  }

  /** Without a Hub that shows every package in one navigation. */
  #renderNavigation() {
    return html`
      <aside class="studio-nav" aria-label=${this.localize.term("contentStudio_sectionLabel")}>
        <div class="studio-brand">
          <umb-icon name="icon-wand"></umb-icon>
          <span>${this.localize.term("contentStudio_sectionLabel")}</span>
        </div>
        ${GROUP_ORDER.map((group) => this.#renderNavGroup(group))}
      </aside>
    `;
  }

  override render() {
    return this._routes.length > 0
      ? html`
          <div class="studio-shell" data-testid="cs-studio-shell">
            ${this.hosted ? nothing : this.#renderNavigation()}
            <div class="studio-main">
              <umbfy-content-studio-studio-toolbar
                .snapshot=${this._snapshot}
              ></umbfy-content-studio-studio-toolbar>
              <div class="studio-content">
                <umb-router-slot
                  .routes=${this._routes}
                  @init=${(event: CustomEvent & { target: { absoluteRouterPath?: string } }) => {
                    this._routerPath = event.target.absoluteRouterPath;
                  }}
                  @change=${(event: CustomEvent & { target: { localActiveViewPath?: string } }) => {
                    this._activePath = event.target.localActiveViewPath;
                  }}
                ></umb-router-slot>
              </div>
            </div>
          </div>
        `
      : nothing;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
        height: 100%;
      }

      .studio-shell {
        display: grid;
        grid-template-columns: minmax(200px, 260px) minmax(0, 1fr);
        height: 100%;
        min-height: 0;
        background: var(--uui-color-background);
        color: var(--uui-color-text);
      }

      :host([hosted]) .studio-shell {
        grid-template-columns: minmax(0, 1fr);
        grid-template-rows: minmax(0, 1fr);
      }

      .studio-nav {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-5) var(--uui-size-space-4);
        border-right: 1px solid var(--uui-color-divider-standalone);
        background: var(--uui-color-surface-alt, var(--uui-color-surface));
        overflow: auto;
      }

      .studio-brand {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        font-weight: 700;
        font-size: var(--uui-type-h4-size);
        padding: 0 var(--uui-size-space-2) var(--uui-size-space-2);
      }

      .nav-group-label {
        font-size: var(--uui-type-small-size);
        font-weight: 700;
        color: var(--uui-color-text-alt);
        padding: var(--uui-size-space-2);
      }

      .nav-list {
        display: flex;
        flex-direction: column;
        gap: 2px;
      }

      .nav-item {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
        color: var(--uui-color-text);
        text-decoration: none;
        min-height: 36px;
      }

      .nav-item:hover {
        background: var(--uui-color-surface-emphasis, var(--uui-color-divider-standalone));
      }

      .nav-item.active {
        background: var(--uui-color-current, var(--uui-color-selected));
        color: var(--uui-color-current-contrast, var(--uui-color-selected-contrast));
        font-weight: 600;
      }

      .nav-item:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 1px;
      }

      .studio-main {
        display: flex;
        flex-direction: column;
        min-width: 0;
        min-height: 0;
      }

      .studio-content {
        flex: 1 1 auto;
        min-height: 0;
        overflow: auto;
      }

      @media (max-width: 900px) {
        .studio-shell {
          grid-template-columns: 1fr;
          grid-template-rows: auto 1fr;
        }

        .studio-nav {
          border-right: none;
          border-bottom: 1px solid var(--uui-color-divider-standalone);
          max-height: 40vh;
        }
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-section-main-views": UmbfyContentStudioSectionMainViewsElement;
  }
}

export default UmbfyContentStudioSectionMainViewsElement;
export { UmbfyContentStudioSectionMainViewsElement as element };
