import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-brand-mark.element.js";

/**
 * Feature page shell: header/content slot + sticky-at-bottom UMBFY attribution footer.
 * Uses flex column with margin-top:auto (not a fixed overlay).
 */
@customElement("umbfy-feature-shell")
export class UmbfyFeatureShellElement extends UmbLitElement {
  override render() {
    return html`
      <div class="shell">
        <div class="body">
          <slot></slot>
        </div>
        <footer class="footer" aria-label="UMBFY">
          <umbfy-brand-mark size="sm" decorative></umbfy-brand-mark>
          <span class="label">${this.localize.term("contentGuard_brand_poweredBy")}</span>
        </footer>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-height: 100%;
    }

    .shell {
      display: flex;
      flex-direction: column;
      min-height: 100%;
      gap: var(--uui-size-space-4);
    }

    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      flex: 1 1 auto;
      min-width: 0;
    }

    .footer {
      margin-top: auto;
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      padding-top: var(--uui-size-space-4);
      border-top: 1px solid var(--uui-color-border);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      opacity: 0.9;
    }

    .label {
      line-height: 1.2;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-feature-shell": UmbfyFeatureShellElement;
  }
}
