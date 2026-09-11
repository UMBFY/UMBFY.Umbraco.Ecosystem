import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_BRAND_HREF, UMBFY_COMPACT_LOGO_SRC } from "../constants.js";

/**
 * Compact UMBFY wordmark for the Hub section toolbar header slot.
 */
@customElement("umbfy-hub-section-brand")
export class UmbfyHubSectionBrandElement extends UmbLitElement {
  override render() {
    return html`
      <a
        class="brand"
        href=${UMBFY_BRAND_HREF}
        target="_blank"
        rel="noopener noreferrer"
        aria-label="UMBFY"
        title="UMBFY">
        <img
          class="logo"
          src=${UMBFY_COMPACT_LOGO_SRC}
          alt="UMBFY"
          width="160"
          height="52"
          decoding="async" />
      </a>
    `;
  }

  static override styles = css`
    :host {
      display: inline-flex;
      align-items: center;
      height: 100%;
      min-width: 0;
    }

    .brand {
      display: inline-flex;
      align-items: center;
      height: 100%;
      padding: 0 var(--uui-size-space-4, 12px);
      text-decoration: none;
      box-sizing: border-box;
      background: #000;
    }

    .brand:focus-visible {
      outline: 2px solid var(--uui-color-focus, #3879ff);
      outline-offset: -2px;
    }

    .logo {
      display: block;
      height: 28px;
      width: auto;
      max-width: min(200px, 40vw);
      object-fit: contain;
      object-position: left center;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-section-brand": UmbfyHubSectionBrandElement;
  }
}
