import {
  css,
  customElement,
  html,
  nothing,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbHeaderAppButtonElement } from "@umbraco-cms/backoffice/components";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { CollaborationConflictGuard } from "../services/collaboration-conflict.service.js";
import { CollaborationEditingContextService } from "../services/collaboration-editing-context.service.js";
import {
  collaborationRealtimeClient,
  type CollaborationConflictInfo,
  type CollaborationTransportClientState,
  type PresenceLocationMap,
  type PresenceUser,
  type ResourceCollaborator,
} from "../services/collaboration-realtime.client.js";
import {
  buildTeamPulseViewModel,
  COLLABORATION_HEADER_ICON,
  initialsFor,
  type TeamPulseAttention,
  type TeamPulseUserRow,
  type TeamPulseViewModel,
} from "../services/collaboration-team-pulse.model.js";
import { normalizeResourceKey } from "../services/collaboration-resource-presence.index.js";
import {
  COLLABORATION_HEADER_TRIGGER_CLASS,
} from "./collaboration-header-app.styles.js";

const POPOVER_ID = "umbfy-collaboration-team-pulse";

@customElement("umbfy-collaboration-header-app")
export class UmbfyCollaborationHeaderAppElement extends UmbHeaderAppButtonElement {
  @state()
  private _users: PresenceUser[] = [];

  @state()
  private _locations: PresenceLocationMap = new Map();

  @state()
  private _collaborators: readonly ResourceCollaborator[] = [];

  @state()
  private _transport: CollaborationTransportClientState = "Disconnected";

  @state()
  private _presenceReady = false;

  @state()
  private _resourceKey?: string;

  @state()
  private _resourceLabel?: string;

  @state()
  private _conflict?: CollaborationConflictInfo;

  @state()
  private _editingWarning?: string;

  @state()
  private _focusResourceKey?: string;

  @state()
  private _focusResourceLabel?: string;

  @state()
  private _focusCollaborators: readonly ResourceCollaborator[] = [];

  #unsubs: Array<() => void> = [];

  connectedCallback(): void {
    super.connectedCallback();
    // Sync current transport/hydration in case the element mounts after connect.
    this._transport = collaborationRealtimeClient.state;
    this._presenceReady = collaborationRealtimeClient.presenceHydrated;
    this.#unsubs.push(
      collaborationRealtimeClient.onStateChange((state) => {
        this._transport = state;
        this._presenceReady = collaborationRealtimeClient.presenceHydrated;
      }),
      collaborationRealtimeClient.onPresenceUsersChange((users) => {
        this._users = users;
        this._presenceReady = collaborationRealtimeClient.presenceHydrated;
      }),
      collaborationRealtimeClient.onPresenceLocationsChange((locations) => {
        this._locations = new Map(locations);
      }),
      collaborationRealtimeClient.onCurrentResourceAwarenessChange((collaborators) => {
        this._collaborators = collaborators;
        this._resourceKey = collaborationRealtimeClient.currentResourceKey;
        this._resourceLabel = collaborationRealtimeClient.currentResourceLabel;
        this._editingWarning = CollaborationEditingContextService.buildWarningMessage(
          collaborators as ResourceCollaborator[],
          collaborationRealtimeClient.authenticatedUserKey,
        );
        this.#syncFocusCollaborators();
      }),
      collaborationRealtimeClient.onConflictStateChange((conflict) => {
        this._conflict = conflict;
        this._resourceKey = collaborationRealtimeClient.currentResourceKey;
        this._resourceLabel =
          conflict?.displayName || collaborationRealtimeClient.currentResourceLabel;
      }),
      collaborationRealtimeClient.onResourcePresenceIndexChange(() => {
        this.#syncFocusCollaborators();
      }),
      collaborationRealtimeClient.onTeamPulseOpenRequest((request) => {
        this._focusResourceKey = request.resourceKey;
        this._focusResourceLabel = request.displayName;
        this.#syncFocusCollaborators();
        this.#openPopover();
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

  get #viewModel(): TeamPulseViewModel {
    const suppressOwnWritePrompt =
      collaborationRealtimeClient.isInOwnPersistGrace() ||
      collaborationRealtimeClient.isSoloEditorOnCurrentResource();
    const conflictForUi =
      suppressOwnWritePrompt &&
      (this._conflict?.state === "ConflictRisk" ||
        this._conflict?.state === "RemoteChangeAvailable")
        ? undefined
        : this._conflict;

    return buildTeamPulseViewModel({
      users: this._users,
      locations: this._locations,
      collaborators: this._collaborators,
      transportState: this._transport,
      presenceReady: this._presenceReady,
      currentResourceKey: this._resourceKey,
      currentResourceLabel: this._resourceLabel,
      conflict: conflictForUi,
      conflictMessage: CollaborationConflictGuard.buildMessage(conflictForUi),
      currentResourceWarning: this._editingWarning,
      selfUserKey: collaborationRealtimeClient.authenticatedUserKey,
      focusResourceKey: this._focusResourceKey,
      focusResourceLabel: this._focusResourceLabel,
      focusCollaborators: this._focusCollaborators,
    });
  }

  #syncFocusCollaborators = (): void => {
    if (!this._focusResourceKey) {
      this._focusCollaborators = [];
      return;
    }
    const key = this._focusResourceKey;
    if (
      this._resourceKey &&
      this._resourceKey.toLowerCase() === key.toLowerCase()
    ) {
      this._focusCollaborators = this._collaborators;
      this._focusResourceLabel =
        this._resourceLabel || this._focusResourceLabel || key;
      return;
    }
    this._focusCollaborators =
      collaborationRealtimeClient.getResourceCollaborators(key);
    const bucket = collaborationRealtimeClient.resourcePresenceIndex.get(
      normalizeResourceKey(key),
    );
    if (bucket?.displayName) {
      this._focusResourceLabel = bucket.displayName;
    }
  };

  #openPopover = (): void => {
    const popover = this.shadowRoot?.getElementById(POPOVER_ID) as
      | (HTMLElement & { showPopover?: () => void })
      | null;
    if (popover && typeof popover.showPopover === "function") {
      popover.showPopover();
      return;
    }
    const button = this.shadowRoot?.querySelector(
      `uui-button.${COLLABORATION_HEADER_TRIGGER_CLASS}`,
    );
    button?.dispatchEvent(new MouseEvent("click", { bubbles: true }));
  };

  #onHeaderTriggerClick = (): void => {
    // Global header open: current resource + team (clear any tree/resource filter).
    this._focusResourceKey = undefined;
    this._focusResourceLabel = undefined;
    this._focusCollaborators = [];
    collaborationRealtimeClient.clearTeamPulseFocus();
  };

  #dismissConflict = (): void => {
    collaborationRealtimeClient.dismissConflictUi();
  };

  #reviewLatest = async (): Promise<void> => {
    await collaborationRealtimeClient.requestReloadLatest();
  };

  render() {
    const model = this.#viewModel;
    return html`
      <uui-button
        look="primary"
        compact
        popovertarget=${POPOVER_ID}
        label=${model.accessibleLabel}
        class=${`${COLLABORATION_HEADER_TRIGGER_CLASS} ${this.#buttonClass(model.attention)}`.trim()}
        @click=${this.#onHeaderTriggerClick}>
        <span class="trigger-inner">
          <uui-icon name=${COLLABORATION_HEADER_ICON}></uui-icon>
          ${this.#renderBadge(model)}
          ${this.#renderAttentionDot(model.attention)}
        </span>
      </uui-button>
      <uui-popover-container id=${POPOVER_ID} placement="bottom-end">
        <umb-popover-layout>
          ${this.#renderTeamPulse(model)}
        </umb-popover-layout>
      </uui-popover-container>
    `;
  }

  #buttonClass(attention: TeamPulseAttention): string {
    if (attention === "unavailable" || attention === "reconnecting") {
      return "state-degraded";
    }
    return "";
  }

  #renderBadge(model: TeamPulseViewModel) {
    if (model.isInitializing) {
      return html`<uui-loader-circle class="loader"></uui-loader-circle>`;
    }
    if (!model.presenceReady) {
      return nothing;
    }
    return html`
          <uui-badge
            class=${model.attention === "conflict"
              ? "badge-conflict"
              : model.attention === "remote"
                ? "badge-remote"
                : ""}
            >${model.onlineCountLabel}</uui-badge
          >
    `;
  }

  #renderAttentionDot(attention: TeamPulseAttention) {
    if (attention !== "conflict" && attention !== "remote") {
      return nothing;
    }
    return html`<span
      class="attention-dot ${attention === "conflict" ? "danger" : "warning"}"
      aria-hidden="true"></span>`;
  }

  #renderTeamPulse(model: TeamPulseViewModel) {
    return html`
      <div class="pulse" role="dialog" aria-label="Team Pulse">
        <header class="pulse-header">
          <div class="pulse-title">Team Pulse</div>
          <div class="pulse-count">
            ${model.presenceStatusLabel}
          </div>
        </header>

        ${model.conflictMessage
          ? html`
              <section class="conflict" role="alert">
                <div class="conflict-row">
                  <uui-icon name="icon-alert"></uui-icon>
                  <div>
                    <div class="conflict-title">${model.conflictMessage}</div>
                    <div class="conflict-copy">
                      ${model.conflict?.state === "ConflictRisk"
                        ? "Your unsaved changes are still here."
                        : "Reload when you are ready to see the latest version."}
                    </div>
                  </div>
                </div>
                <div class="conflict-actions">
                  <uui-button
                    look="primary"
                    color=${model.conflict?.state === "ConflictRisk"
                      ? "warning"
                      : "default"}
                    label="Review latest"
                    @click=${this.#reviewLatest}
                    >Review latest</uui-button
                  >
                  <uui-button look="secondary" label="Dismiss" @click=${this.#dismissConflict}
                    >Dismiss</uui-button
                  >
                </div>
              </section>
            `
          : nothing}

        ${this._editingWarning && !model.conflictMessage && !model.isResourceFiltered
          ? html`<div class="inline-warning" role="status">${this._editingWarning}</div>`
          : nothing}

        <uui-scroll-container class="pulse-scroll">
          <section class="section">
            <div class="section-label">
              ${model.isResourceFiltered ? "Resource" : "Current resource"}
            </div>
            ${model.currentResourceKey
              ? html`
                  <div class="resource-name">
                    ${model.currentResourceLabel || model.currentResourceKey}
                  </div>
                  ${model.currentResourceRows.length > 0
                    ? html`<ul class="rows">
                        ${model.currentResourceRows.map((row) => this.#renderRow(row))}
                      </ul>`
                    : html`<div class="empty">${model.emptyResourceMessage}</div>`}
                `
              : html`<div class="empty">${model.emptyResourceMessage}</div>`}
          </section>

          ${model.isResourceFiltered
            ? nothing
            : html`
                <uui-divider></uui-divider>
                <section class="section">
                  <div class="section-label">Team</div>
                  ${model.isInitializing
                    ? html`<div class="empty">Loading collaborators…</div>`
                    : model.teamRows.length > 0
                      ? html`<ul class="rows">
                          ${model.teamRows.map((row) => this.#renderRow(row, true))}
                        </ul>`
                      : html`<div class="empty">${model.emptyTeamMessage}</div>`}
                </section>
              `}
        </uui-scroll-container>

        ${model.connectionMessage
          ? html`<footer class="connection" role="status">${model.connectionMessage}</footer>`
          : nothing}
      </div>
    `;
  }

  #renderRow(row: TeamPulseUserRow, showExtra = false) {
    const emphasis =
      row.hasUnsavedChanges || row.activity === "UnsavedChanges"
        ? "unsaved"
        : row.activity === "Editing"
          ? "editing"
          : row.status === "Away"
            ? "away"
            : "viewing";

    return html`
      <li class="row ${emphasis}">
        <span class="avatar" aria-hidden="true">${initialsFor(row.displayName)}</span>
        <span class="meta">
          <span class="name">${row.displayName}</span>
          <span class="detail">${row.primaryLine}</span>
          ${showExtra && row.secondaryCount > 0
            ? html`<span class="extra">+${row.secondaryCount} other location${row.secondaryCount === 1 ? "" : "s"}</span>`
            : nothing}
        </span>
        <uui-tag
          look=${emphasis === "unsaved"
            ? "danger"
            : emphasis === "editing"
              ? "primary"
              : "default"}
          class="tag"
          >${row.hasUnsavedChanges || row.activity === "UnsavedChanges"
            ? "Unsaved"
            : row.activity === "Editing"
              ? "Editing"
              : row.activity === "Viewing"
                ? "Viewing"
                : row.status === "Away"
                  ? "Away"
                  : "Online"}</uui-tag
        >
      </li>
    `;
  }

  static override styles = [
    ...UmbHeaderAppButtonElement.styles,
    UmbTextStyles,
    css`
      :host {
        display: inline-flex;
        align-items: center;
      }

      .header-trigger {
        font-size: 18px;
        --uui-button-background-color: var(--umb-header-app-button-background-color, transparent);
        --uui-button-background-color-hover: var(
          --umb-header-app-button-background-color-hover,
          var(--uui-color-emphasis)
        );
      }

      .state-degraded {
        opacity: 0.72;
      }

      .trigger-inner {
        position: relative;
        display: inline-flex;
        align-items: center;
        gap: 0.15rem;
      }

      .loader {
        width: 0.85rem;
        height: 0.85rem;
        margin-left: 0.15rem;
      }

      uui-badge {
        position: absolute;
        top: -0.45rem;
        right: -0.7rem;
        font-size: 0.65rem;
        min-width: 1.1rem;
        pointer-events: none;
      }

      .badge-conflict {
        --uui-badge-background: var(--uui-color-danger);
      }

      .badge-remote {
        --uui-badge-background: var(--uui-color-warning);
      }

      .attention-dot {
        position: absolute;
        bottom: -0.1rem;
        right: -0.15rem;
        width: 0.4rem;
        height: 0.4rem;
        border-radius: 50%;
        background: var(--uui-color-warning);
      }

      .attention-dot.danger {
        background: var(--uui-color-danger);
      }

      umb-popover-layout {
        width: min(400px, 92vw);
      }

      .pulse {
        display: flex;
        flex-direction: column;
        max-height: min(70vh, 560px);
        color: var(--uui-color-text);
        background: var(--uui-color-surface);
      }

      .pulse-header {
        display: flex;
        justify-content: space-between;
        align-items: baseline;
        gap: 1rem;
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border-bottom: 1px solid var(--uui-color-border);
      }

      .pulse-title {
        font-weight: 600;
        font-size: var(--uui-type-default-size);
      }

      .pulse-count {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        white-space: nowrap;
      }

      .pulse-scroll {
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        max-height: 26rem;
      }

      .section {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .section-label {
        text-transform: uppercase;
        letter-spacing: 0.04em;
        font-size: 0.7rem;
        color: var(--uui-color-text-alt);
        font-weight: 600;
      }

      .resource-name {
        font-weight: 600;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .rows {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .row {
        display: grid;
        grid-template-columns: auto 1fr auto;
        gap: var(--uui-size-space-3);
        align-items: center;
        min-width: 0;
      }

      .avatar {
        width: 1.75rem;
        height: 1.75rem;
        border-radius: 50%;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        font-size: 0.7rem;
        font-weight: 600;
        background: var(--uui-color-surface-alt);
        color: var(--uui-color-text);
      }

      .meta {
        display: flex;
        flex-direction: column;
        min-width: 0;
        gap: 0.1rem;
      }

      .name,
      .detail,
      .extra {
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .name {
        font-weight: 600;
      }

      .detail,
      .extra,
      .empty,
      .conflict-copy,
      .inline-warning,
      .connection {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .row.away .name,
      .row.away .detail {
        opacity: 0.75;
      }

      .tag {
        justify-self: end;
      }

      .conflict {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border-bottom: 1px solid var(--uui-color-border);
        background: color-mix(in srgb, var(--uui-color-warning) 12%, transparent);
      }

      .conflict-row {
        display: grid;
        grid-template-columns: auto 1fr;
        gap: var(--uui-size-space-3);
        align-items: start;
      }

      .conflict-title {
        font-weight: 600;
      }

      .conflict-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .inline-warning {
        padding: var(--uui-size-space-3) var(--uui-size-space-5);
        border-bottom: 1px solid var(--uui-color-border);
      }

      .connection {
        padding: var(--uui-size-space-3) var(--uui-size-space-5);
        border-top: 1px solid var(--uui-color-border);
      }

      uui-divider {
        margin: var(--uui-size-space-4) 0;
      }
    `,
  ];
}

export default UmbfyCollaborationHeaderAppElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-collaboration-header-app": UmbfyCollaborationHeaderAppElement;
  }
}
