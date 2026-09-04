import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-feature-footer.element.js";

/**
 * Feature page shell: content slot + sticky-at-bottom UMBFY attribution.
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
        <umbfy-feature-footer></umbfy-feature-footer>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      min-height: 100%;
      box-sizing: border-box;
    }

    .shell {
      display: flex;
      flex-direction: column;
      min-height: 100%;
      height: 100%;
      gap: var(--uui-size-space-5);
      box-sizing: border-box;
    }

    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      flex: 1 1 auto;
      min-width: 0;
      min-height: 0;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-feature-shell": UmbfyFeatureShellElement;
  }
}
