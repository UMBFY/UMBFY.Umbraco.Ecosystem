import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { CollaborationEditingContextService } from "../services/collaboration-editing-context.service.js";
import {
  collaborationRealtimeClient,
  type PresenceLocationMap,
  type PresenceUser,
  type ResourceCollaborator,
} from "../services/collaboration-realtime.client.js";

@customElement("umbfy-collaboration-header-app")
export class UmbfyCollaborationHeaderAppElement extends UmbLitElement {
  @state()
  private _users: PresenceUser[] = [];

  @state()
  private _locations: PresenceLocationMap = new Map();

  @state()
  private _warning?: string;

  @state()
  private _open = false;

  #unsubs: Array<() => void> = [];

  connectedCallback(): void {
    super.connectedCallback();
    this.#unsubs.push(
      collaborationRealtimeClient.onPresenceUsersChange((users) => {
        this._users = users;
      }),
      collaborationRealtimeClient.onPresenceLocationsChange((locations) => {
        this._locations = new Map(locations);
      }),
      collaborationRealtimeClient.onCurrentResourceAwarenessChange((collaborators) => {
        this._warning = CollaborationEditingContextService.buildWarningMessage(
          collaborators as ResourceCollaborator[],
        );
      }),
    );
  }

  disconnectedCallback(): void {
    for (const unsub of this.#unsubs) {
      unsub();
    }
    this.#unsubs = [];
    super.disconnectedCallback();
  }

  #toggleList = (): void => {
    this._open = !this._open;
  };

  render() {
    const count = this._users.length;
    return html`
      <button
        type="button"
        class="trigger"
        title=${this._warning ?? "Online collaborators"}
        @click=${this.#toggleList}
        aria-expanded=${this._open ? "true" : "false"}>
        👥 ${count}
      </button>
      ${this._open
        ? html`
            <div class="panel" role="dialog" aria-label="Online collaborators">
              <div class="heading">Online</div>
              ${this._warning
                ? html`<div class="warning" role="status">${this._warning}</div>`
                : null}
              ${count === 0
                ? html`<div class="empty">No one else is online</div>`
                : html`
                    <ul class="list">
                      ${this._users.map((user) => {
                        const location = this._locations.get(user.userKey);
                        return html`<li title=${user.status}>
                          <span class="name">${user.displayName}</span>
                          ${location
                            ? html`<span class="location">${location}</span>`
                            : null}
                        </li>`;
                      })}
                    </ul>
                  `}
            </div>
          `
        : null}
    `;
  }

  static styles = css`
    :host {
      position: relative;
      display: inline-flex;
      align-items: center;
    }

    .trigger {
      border: 0;
      background: transparent;
      color: inherit;
      font: inherit;
      font-size: var(--uui-font-size-3);
      cursor: pointer;
      white-space: nowrap;
      padding: 0.15rem 0.35rem;
    }

    .panel {
      position: absolute;
      top: calc(100% + 0.35rem);
      right: 0;
      min-width: 10rem;
      max-width: 16rem;
      padding: 0.5rem 0.65rem;
      background: var(--uui-color-surface, #fff);
      color: var(--uui-color-text, #1b1b1b);
      border: 1px solid var(--uui-color-border, #d8d8d8);
      box-shadow: 0 4px 16px rgba(0, 0, 0, 0.08);
      z-index: 20;
    }

    .heading {
      font-weight: 600;
      margin-bottom: 0.35rem;
    }

    .warning {
      margin-bottom: 0.45rem;
      font-size: var(--uui-font-size-2, 0.85rem);
      opacity: 0.9;
    }

    .list {
      list-style: none;
      margin: 0;
      padding: 0;
    }

    .list li {
      padding: 0.25rem 0;
      display: flex;
      flex-direction: column;
      gap: 0.05rem;
    }

    .name {
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .location {
      opacity: 0.7;
      font-size: var(--uui-font-size-2, 0.85rem);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .empty {
      opacity: 0.7;
      font-size: var(--uui-font-size-2, 0.85rem);
    }
  `;
}

export default UmbfyCollaborationHeaderAppElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-collaboration-header-app": UmbfyCollaborationHeaderAppElement;
  }
}
