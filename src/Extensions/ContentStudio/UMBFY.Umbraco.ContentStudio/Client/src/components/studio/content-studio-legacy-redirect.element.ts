import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ManifestDashboard, UmbDashboardElement } from "@umbraco-cms/backoffice/dashboard";
import { CONTENT_STUDIO_SECTION_PATH } from "../../constants.js";

const LEGACY_PATH_MAP: Record<string, string> = {
  "content-studio": "content-explorer",
  "content-studio-mappings": "settings",
  "content-studio-ai": "settings",
  "content-studio-business-intelligence": "business-brand",
};

/**
 * Temporary bridge from legacy Content/Settings dashboards into the unified Studio section.
 */
@customElement("umbfy-content-studio-legacy-redirect")
export class ContentStudioLegacyRedirectElement extends UmbLitElement implements UmbDashboardElement {
  @property({ attribute: false })
  manifest?: ManifestDashboard;

  @property({ type: String })
  destination = "overview";

  #resolvedDestination(): string {
    const pathname = this.manifest?.meta?.pathname?.trim();
    if (pathname && LEGACY_PATH_MAP[pathname]) {
      return LEGACY_PATH_MAP[pathname];
    }
    return this.destination || "overview";
  }

  #href(): string {
    // Backoffice absolute path — never navigate the public front-end host.
    return `/umbraco${CONTENT_STUDIO_SECTION_PATH}/view/${this.#resolvedDestination()}`;
  }

  override connectedCallback(): void {
    super.connectedCallback();
    // Prefer router navigation when available; fall back to location assign.
    globalThis.setTimeout(() => {
      globalThis.location.assign(this.#href());
    }, 0);
  }

  override render() {
    return html`
      <div class="redirect" data-testid="cs-legacy-redirect">
        <p>${this.localize.term("contentStudio_legacyRedirectBody")}</p>
        <a href=${this.#href()}>${this.localize.term("contentStudio_legacyRedirectLink")}</a>
      </div>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      .redirect {
        padding: var(--uui-size-space-6);
      }

      a {
        color: var(--uui-color-interactive);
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
