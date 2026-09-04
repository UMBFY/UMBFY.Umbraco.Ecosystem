import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMBFY_BRAND_MARK_SRC } from "./brand-assets.js";

@customElement("umbfy-brand-mark")
export class UmbfyBrandMarkElement extends UmbLitElement {
  @property({ type: String })
  size: "sm" | "md" = "md";

  @property({ type: Boolean, attribute: "decorative" })
  decorative = true;

  override render() {
    const px = this.size === "sm" ? 18 : 28;
    if (this.decorative) {
      return html`
        <img
          class="mark"
          src=${UMBFY_BRAND_MARK_SRC}
          width=${px}
          height=${px}
          alt=""
          aria-hidden="true"
          decoding="async"
        />
      `;
    }

    return html`
      <img
        class="mark"
        src=${UMBFY_BRAND_MARK_SRC}
        width=${px}
        height=${px}
        alt="UMBFY"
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
    "umbfy-brand-mark": UmbfyBrandMarkElement;
  }
}
