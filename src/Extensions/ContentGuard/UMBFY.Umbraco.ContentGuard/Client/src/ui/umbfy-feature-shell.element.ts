import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-feature-footer.element.js";

/**
 * Feature page shell: content slot + sticky-at-bottom UMBFY attribution.
 * Short pages: footer sits at bottom via min-height + margin-top:auto.
 * Long pages: shell grows with content and footer follows (no fixed overlay).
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
      min-height: 100%;
      box-sizing: border-box;
    }

    .shell {
      display: flex;
      flex-direction: column;
      min-height: 100%;
      gap: var(--uui-size-space-5);
      box-sizing: border-box;
    }

    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      flex: 1 0 auto;
      min-width: 0;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-feature-shell": UmbfyFeatureShellElement;
  }
}
