import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestDashboard, UmbDashboardElement } from "@umbraco-cms/backoffice/dashboard";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import {
  CONTENT_STUDIO_SECTION_ALIAS,
  CONTENT_STUDIO_SECTION_PATH,
} from "../../constants.js";
import "../content-studio-dashboard.element.js";
import "../content-studio-ai-providers.element.js";
import "../content-studio-mappings-settings.element.js";
import "../content-studio-business-intelligence.element.js";

const LEGACY_PATH_MAP: Record<string, string> = {
  "content-studio": "content-explorer",
  "content-studio-mappings": "settings",
  "content-studio-ai": "settings",
  "content-studio-business-intelligence": "business-brand",
};

/**
 * Permission-aware migration bridge from legacy Content/Settings dashboards.
 * Redirects into the Studio section only when the user is allowed that section;
 * otherwise keeps the existing dashboard components so editors without Studio access
 * retain their workflows. Never elevates permissions.
 */
@customElement("umbfy-content-studio-legacy-redirect")
export class ContentStudioLegacyRedirectElement extends UmbLitElement implements UmbDashboardElement {
  @property({ attribute: false })
  manifest?: ManifestDashboard;

  @property({ type: String })
  destination = "overview";

  @state()
  private _hasStudioSection?: boolean;

  @state()
  private _redirectArmed = false;

  constructor() {
    super();
    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (ctx) => {
      this.observe(
        ctx?.allowedSections,
        (sections) => {
          this._hasStudioSection = !!sections?.includes(CONTENT_STUDIO_SECTION_ALIAS);
          if (this._hasStudioSection) {
            this.#armRedirect();
          }
        },
        "_csLegacySections",
      );
    });
  }

  #resolvedDestination(): string {
    const pathname = this.manifest?.meta?.pathname?.trim();
    if (pathname && LEGACY_PATH_MAP[pathname]) {
      return LEGACY_PATH_MAP[pathname];
    }
    return this.destination || "overview";
  }

  #href(): string {
    return `/umbraco${CONTENT_STUDIO_SECTION_PATH}/view/${this.#resolvedDestination()}`;
  }

  #armRedirect(): void {
    if (this._redirectArmed) return;
    this._redirectArmed = true;
    globalThis.setTimeout(() => {
      if (!this.isConnected || !this._hasStudioSection) return;
      globalThis.location.assign(this.#href());
    }, 0);
  }

  #renderLegacySurface() {
    const pathname = this.manifest?.meta?.pathname?.trim() ?? "";
    switch (pathname) {
      case "content-studio-mappings":
        return html`<umbfy-content-studio-mappings-settings></umbfy-content-studio-mappings-settings>`;
      case "content-studio-ai":
        return html`<umbfy-content-studio-ai-providers></umbfy-content-studio-ai-providers>`;
      case "content-studio-business-intelligence":
        return html`<umbfy-content-studio-business-intelligence></umbfy-content-studio-business-intelligence>`;
      case "content-studio":
      default:
        return html`<umbfy-content-studio-dashboard></umbfy-content-studio-dashboard>`;
    }
  }

  override render() {
    if (this._hasStudioSection === undefined) {
      return html`<div class="pending" data-testid="cs-legacy-pending"><uui-loader></uui-loader></div>`;
    }

    if (this._hasStudioSection) {
      return html`
        <div class="redirect" data-testid="cs-legacy-redirect">
          <p>${this.localize.term("contentStudio_legacyRedirectBody")}</p>
          <a href=${this.#href()}>${this.localize.term("contentStudio_legacyRedirectLink")}</a>
        </div>
      `;
    }

    return html`
      <div class="compat" data-testid="cs-legacy-compat">
        ${this.#renderLegacySurface()}
      </div>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      .pending,
      .redirect {
        padding: var(--uui-size-space-6);
      }

      a {
        color: var(--uui-color-interactive);
      }

      .compat {
        display: block;
        min-height: 100%;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-legacy-redirect": ContentStudioLegacyRedirectElement;
  }
}

export default ContentStudioLegacyRedirectElement;
export { ContentStudioLegacyRedirectElement as element };
