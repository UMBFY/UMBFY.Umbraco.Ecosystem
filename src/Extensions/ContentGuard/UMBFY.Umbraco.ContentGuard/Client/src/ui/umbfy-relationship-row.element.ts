import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "./umbfy-status-badge.element.js";

export type UmbfyRelationshipMeta = { label: string; value: string };
export type UmbfyRelationshipAction = { id: string; label: string };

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

  @property({ attribute: false })
  actions: UmbfyRelationshipAction[] = [];

  #onOpen(): void {
    this.dispatchEvent(new CustomEvent("umbfy-open", { bubbles: true, composed: true }));
  }

  #onAction(id: string): void {
    this.dispatchEvent(
      new CustomEvent("umbfy-action", {
        detail: { id },
        bubbles: true,
        composed: true,
      }),
    );
  }

  override render() {
    const actionButtons =
      this.actions.length > 0
        ? this.actions.map(
            (action) => html`
              <uui-button
                look="secondary"
                label=${action.label}
                @click=${() => this.#onAction(action.id)}
                >${action.label}</uui-button
              >
            `,
          )
        : this.canOpen
          ? [
              html`<uui-button
                look="secondary"
                label=${this.openLabel}
                @click=${this.#onOpen}
                >${this.openLabel}</uui-button
              >`,
            ]
          : [];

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
          <div class="actions">${actionButtons}</div>
        </div>
        ${this.meta.length
          ? html`<div class="meta">
              ${this.meta.map(
                (entry) =>
                  html`<span
                    ><span class="meta-label">${entry.label}:</span> ${entry.value}</span
                  >`,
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
      word-break: break-word;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-left: auto;
    }

    .meta {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .meta-label {
      color: var(--uui-color-text);
      font-weight: 600;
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
