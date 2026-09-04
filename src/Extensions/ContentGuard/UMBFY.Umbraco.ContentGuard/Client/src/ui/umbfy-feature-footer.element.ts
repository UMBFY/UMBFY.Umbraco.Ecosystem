import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-brand-mark.element.js";

/** Subtle sticky-at-bottom attribution footer for package feature views. */
@customElement("umbfy-feature-footer")
export class UmbfyFeatureFooterElement extends UmbLitElement {
  override render() {
    return html`
      <footer class="footer" aria-label="UMBFY">
        <umbfy-brand-mark size="sm" decorative></umbfy-brand-mark>
        <span class="label">${this.localize.term("contentGuard_brand_poweredBy")}</span>
      </footer>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      margin-top: auto;
    }

    .footer {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      padding-top: var(--uui-size-space-4);
      border-top: 1px solid var(--uui-color-border);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .label {
      line-height: 1.2;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-feature-footer": UmbfyFeatureFooterElement;
  }
}
