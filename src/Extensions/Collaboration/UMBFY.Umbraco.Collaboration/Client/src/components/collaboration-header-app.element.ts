import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { CollaborationConflictGuard } from "../services/collaboration-conflict.service.js";
import { CollaborationEditingContextService } from "../services/collaboration-editing-context.service.js";
import {
  collaborationRealtimeClient,
  type CollaborationConflictInfo,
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
  private _conflict?: CollaborationConflictInfo;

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
      collaborationRealtimeClient.onConflictStateChange((conflict) => {
        this._conflict = conflict;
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

  #dismissConflict = (): void => {
    collaborationRealtimeClient.dismissConflictUi();
  };

  #conflictMessage(): string | undefined {
    return CollaborationConflictGuard.buildMessage(this._conflict);
  }

  render() {
    const count = this._users.length;
    const conflictMessage = this.#conflictMessage();
    const title = conflictMessage ?? this._warning ?? "Online collaborators";
    return html`
      <button
        type="button"
        class="trigger"
        title=${title}
        @click=${this.#toggleList}
        aria-expanded=${this._open ? "true" : "false"}>
        👥 ${count}${conflictMessage ? " ⚠" : ""}
      </button>
      ${this._open
        ? html`
            <div class="panel" role="dialog" aria-label="Online collaborators">
              <div class="heading">Online</div>
              ${conflictMessage
                ? html`<div class="conflict" role="alert">
                    <div>${conflictMessage}</div>
                    <button type="button" class="dismiss" @click=${this.#dismissConflict}>
                      Dismiss
                    </button>
                  </div>`
                : null}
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

    .warning,
    .conflict {
      margin-bottom: 0.45rem;
      font-size: var(--uui-font-size-2, 0.85rem);
      opacity: 0.9;
    }

    .conflict {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
    }

    .dismiss {
      align-self: flex-start;
      border: 1px solid var(--uui-color-border, #d8d8d8);
      background: transparent;
      color: inherit;
      font: inherit;
      font-size: var(--uui-font-size-2, 0.85rem);
      cursor: pointer;
      padding: 0.15rem 0.4rem;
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
