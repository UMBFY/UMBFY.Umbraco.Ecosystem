import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_LOGO_SRC } from "../constants.js";

@customElement("umbfy-hub-brand-mark")
export class UmbfyHubBrandMarkElement extends UmbLitElement {
  @property({ type: String })
  size: "sm" | "md" | "lg" = "md";

  @property({ type: Boolean, attribute: "decorative" })
  decorative = false;

  override render() {
    const px = this.size === "sm" ? 20 : this.size === "lg" ? 40 : 28;
    return html`
      <img
        class="mark"
        src=${UMBFY_LOGO_SRC}
        width=${px}
        height=${px}
        alt=${this.decorative ? "" : "UMBFY"}
        aria-hidden=${this.decorative ? "true" : "false"}
        decoding="async"
      />
    `;
  }

  static override styles = css`
    :host {
      display: inline-flex;
      flex-shrink: 0;
      line-height: 0;
    }

    .mark {
      display: block;
      border-radius: var(--uui-border-radius);
      object-fit: cover;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-brand-mark": UmbfyHubBrandMarkElement;
  }
}
