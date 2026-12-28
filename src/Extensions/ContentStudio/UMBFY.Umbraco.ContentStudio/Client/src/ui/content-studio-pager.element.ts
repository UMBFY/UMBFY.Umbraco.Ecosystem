import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/** Previous and next for a list. Shows nothing when everything fits on one page. Fires "skip" with the new start. */
@customElement("umbfy-content-studio-pager")
export class ContentStudioPagerElement extends UmbLitElement {
  @property({ attribute: false })
  list?: { skip: number; take: number; total: number };

  #go(skip: number) {
    this.dispatchEvent(new CustomEvent<number>("skip", { detail: Math.max(0, skip) }));
  }

  override render() {
    if (!this.list || this.list.take <= 0) return nothing;
    const { skip, take, total } = this.list;
    if (skip <= 0 && total <= take) return nothing;
    const label = this.localize.term(
      "contentStudio_inventoryPage",
      String(Math.floor(skip / take) + 1),
      String(Math.max(1, Math.ceil(total / take))),
    );
    return html`<nav aria-label=${label}>
      <uui-button look="secondary" ?disabled=${skip <= 0} @click=${() => this.#go(skip - take)}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span>${label}</span>
      <uui-button look="secondary" ?disabled=${skip + take >= total} @click=${() => this.#go(skip + take)}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </nav>`;
  }

  static override styles = css`
    nav {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      margin-top: var(--uui-size-space-4);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-pager": ContentStudioPagerElement;
  }
}
