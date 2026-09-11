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
import type { ManifestSection, UmbSectionElement } from "@umbraco-cms/backoffice/section";
import { UMB_MARK_ATTRIBUTE_NAME } from "@umbraco-cms/backoffice/const";
import UmbfyHubSectionMainViewsElement from "./umbfy-hub-section-main-views.element.js";

/**
 * Hub section host — same as Umbraco default section, but routes into Hub main-views
 * so the compact brand logo can occupy the empty toolbar header slot.
 */
@customElement("umbfy-hub-section")
export class UmbfyHubSectionElement extends UmbLitElement implements UmbSectionElement {
  manifest?: ManifestSection;

  @state()
  private _routes?: Array<Record<string, unknown>>;

  @state()
  private _sidebarApps?: Array<{ alias: string; component?: HTMLElement; manifest: { alias: string } }>;

  @state()
  private _splitPanelPosition = "300px";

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

        this.#createRoutes(routes);
      },
      "umbRouteExtensionApisInitializer",
    );
  }

  #createRoutes(routes: Array<Record<string, unknown>>): void {
    this._routes = [
      ...routes,
      {
        path: "**",
        component: UmbfyHubSectionMainViewsElement,
        setup: (element: UmbfyHubSectionMainViewsElement) => {
          element.sectionAlias = this.manifest?.alias;
        },
      },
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
        ${this._sidebarApps && this._sidebarApps.length > 0
          ? html`
              <umb-section-sidebar slot="start">
                ${repeat(
                  this._sidebarApps,
                  (app) => app.alias,
                  (app) => app.component,
                )}
              </umb-section-sidebar>
            `
          : nothing}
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
        height: 100%;
        display: flex;
      }

      umb-split-panel {
        --umb-split-panel-start-min-width: 200px;
        --umb-split-panel-start-max-width: 400px;
        --umb-split-panel-end-min-width: 600px;
        --umb-split-panel-slot-overflow: visible;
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
