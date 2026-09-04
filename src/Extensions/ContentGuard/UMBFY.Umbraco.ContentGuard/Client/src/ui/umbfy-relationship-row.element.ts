import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type UmbfyRelationshipMeta = { label: string; value: string };

@customElement("umbfy-relationship-row")
export class UmbfyRelationshipRowElement extends UmbLitElement {
  @property({ type: String })
  name = "";

  @property({ type: String })
  path = "";

  @property({ type: String })
  openLabel = "";

  @property({ type: Boolean })
  canOpen = false;

  @property({ attribute: false })
  badges: Array<{ label: string; color?: "positive" | "warning" | "danger" | "default" }> = [];

  @property({ attribute: false })
  meta: UmbfyRelationshipMeta[] = [];

  #onOpen(): void {
    this.dispatchEvent(new CustomEvent("umbfy-open", { bubbles: true, composed: true }));
  }

  override render() {
    return html`
      <uui-box class="item">
        <div class="header">
          ${this.badges.map(
            (badge) =>
              html`<umbfy-status-badge
                .label=${badge.label}
                .color=${badge.color ?? "default"}
              ></umbfy-status-badge>`,
          )}
          <strong class="name">${this.name}</strong>
          ${this.canOpen
            ? html`<uui-button
                look="secondary"
                label=${this.openLabel}
                @click=${this.#onOpen}
                >${this.openLabel}</uui-button
              >`
            : nothing}
        </div>
        ${this.meta.length
          ? html`<div class="meta">
              ${this.meta.map(
                (entry) => html`<span>${entry.label}: ${entry.value}</span>`,
              )}
            </div>`
          : nothing}
        ${this.path ? html`<p class="path">${this.path}</p>` : nothing}
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .header {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
      margin-bottom: var(--uui-size-space-2);
    }

    .name {
      flex: 1;
      min-width: 8rem;
    }

    .meta {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .path {
      margin: var(--uui-size-space-2) 0 0;
      word-break: break-word;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-relationship-row": UmbfyRelationshipRowElement;
  }
}
