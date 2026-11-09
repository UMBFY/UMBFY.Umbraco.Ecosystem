import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_BRAND_HREF } from "../constants.js";
import "./umbfy-hub-brand-mark.element.js";

/**
 * UMBFY mark and wordmark for the Hub section toolbar header slot. Uses the backoffice theme colours, so it reads on
 * light and dark themes (no fixed black box).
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
        aria-label="UMBFY documentation (opens in a new tab)"
        title="UMBFY documentation">
        <umbfy-hub-brand-mark size="md" decorative></umbfy-hub-brand-mark>
        <span class="wordmark">UMBFY</span>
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
      gap: var(--uui-size-space-2, 8px);
      height: 100%;
      padding: 0 var(--uui-size-space-5, 20px);
      text-decoration: none;
      box-sizing: border-box;
      color: var(--uui-color-text);
    }

    .brand:hover .wordmark {
      color: var(--uui-color-interactive-emphasis);
    }

    .brand:focus-visible {
      outline: 2px solid var(--uui-color-focus, #3879ff);
      outline-offset: -2px;
    }

    .wordmark {
      font-weight: 800;
      font-size: 1.05rem;
      letter-spacing: 0.12em;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-section-brand": UmbfyHubSectionBrandElement;
  }
}
