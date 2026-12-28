import {
  css,
  customElement,
  html,
  nothing,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbHeaderAppButtonElement } from "@umbraco-cms/backoffice/components";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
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
  type TeamPulseUserRow,
  type TeamPulseViewModel,
} from "../services/collaboration-team-pulse.model.js";
import { normalizeResourceKey } from "../services/collaboration-resource-presence.index.js";
import {
  COLLABORATION_HEADER_TRIGGER_CLASS,
} from "./collaboration-header-app.styles.js";

import {
  headerAttention,
  headerLabel,
  preferredHeaderTab,
  unreadBadge,
  type CollaborationHeaderTab,
  type HeaderAttention,
} from "../services/collaboration-header.model.js";
import "./collaboration-discussion-panel.element.js";
import "./edit-reservation.element.js";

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

  @state()
  private _tab: CollaborationHeaderTab = "messages";

  @state()
  private _unread?: number;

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
        this._tab = "team";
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
    // Presence cannot prove that another tab or a departed editor did not save.
    const conflictForUi = this._conflict;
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
      if (!popover.matches(":popover-open")) popover.showPopover();
      return;
    }
    const button = this.shadowRoot?.querySelector(
      `uui-button.${COLLABORATION_HEADER_TRIGGER_CLASS}`,
    );
    button?.dispatchEvent(new MouseEvent("click", { bubbles: true }));
  };

  #onHeaderTriggerClick = (): void => {
    if (this.shadowRoot?.getElementById(POPOVER_ID)?.matches(":popover-open")) return;
    // Global header open: clear a focused resource and surface actionable notifications.
    this._tab = preferredHeaderTab(this._tab, headerAttention(this.#viewModel), this._unread);
    this._focusResourceKey = undefined;
    this._focusResourceLabel = undefined;
    this._focusCollaborators = [];
    collaborationRealtimeClient.clearTeamPulseFocus();
    const panel = this.shadowRoot?.querySelector("umbfy-collaboration-discussion-panel");
    void panel?.refresh();
  };

  #close = (): void => {
    const popover = this.shadowRoot?.getElementById(POPOVER_ID);
    if (popover?.matches(":popover-open")) popover.hidePopover();
  };

  #dismissConflict = (): void => {
    collaborationRealtimeClient.dismissConflictUi();
  };

  #reviewLatest = async (): Promise<void> => {
    this.#close();
    if (!await collaborationRealtimeClient.requestConflictReview()) {
      const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
      notifications?.peek("warning", { data: { headline: "Collaboration", message: "Open the affected content or media item to review its saved changes." } });
    }
  };

  render() {
    const model = this.#viewModel;
    const attention = headerAttention(model);
    return html`
      <uui-button
        look="primary"
        compact
        popovertarget=${POPOVER_ID}
        label=${headerLabel(this._unread, attention)}
        class=${COLLABORATION_HEADER_TRIGGER_CLASS}
        @click=${this.#onHeaderTriggerClick}>
        <span class="trigger-inner">
          <uui-icon name=${COLLABORATION_HEADER_ICON}></uui-icon>
          ${this.#renderBadge()}
          ${this.#renderAttentionDot(attention)}
        </span>
      </uui-button>
      <uui-popover-container id=${POPOVER_ID} placement="bottom-end" margin="8">
        <umb-popover-layout>
          <section class="collaboration-panel" role="dialog" aria-label="Collaboration">
            <header class="panel-header">
              <strong>Collaboration</strong>
              <uui-button compact label="Close collaboration" @click=${this.#close}>Close</uui-button>
            </header>
            <uui-button-group class="collaboration-view-switcher" role="group" aria-label="Collaboration views">
              <uui-button type="button" compact data-view="messages"
                label=${"Messages" + (this._unread ? " (" + this._unread + " unread)" : "") + (this._tab === "messages" ? ", selected" : "")}
                look=${this._tab === "messages" ? "primary" : "outline"} aria-pressed=${String(this._tab === "messages")}
                @click=${() => { this._tab = "messages"; }}>
                <span class="tab-label">Messages ${this._unread ? html`<span class="tab-count unread-count">${unreadBadge(this._unread)}</span>` : nothing}</span>
              </uui-button>
              <uui-button type="button" compact data-view="changes"
                label=${"Changes" + (this._tab === "changes" ? ", selected" : "")}
                look=${this._tab === "changes" ? "primary" : "outline"} aria-pressed=${String(this._tab === "changes")}
                @click=${() => { this._tab = "changes"; }}><span class="tab-label">Changes</span></uui-button>
              <uui-button type="button" compact data-view="team"
                label=${"Team" + (model.presenceReady ? " (" + model.onlineCountLabel + " online)" : "") + (this._tab === "team" ? ", selected" : "")}
                look=${this._tab === "team" ? "primary" : "outline"} aria-pressed=${String(this._tab === "team")}
                @click=${() => { this._tab = "team"; }}>
                <span class="tab-label">Team ${model.presenceReady ? html`<span class="tab-count">${model.onlineCountLabel}</span>` : nothing}</span>
              </uui-button>
            </uui-button-group>
            ${this.#renderConflict(model)}
            <div class="panel-body">
              <umbfy-collaboration-discussion-panel
                role="region"
                aria-label=${this._tab === "changes" ? "Changes" : "Messages"}
                .tab=${this._tab}
                ?hidden=${this._tab === "team"}
                @collaboration-open-discussion=${this.#close}
                @collaboration-unread-count=${(event: CustomEvent<number | undefined>) => { this._unread = event.detail; }}
              ></umbfy-collaboration-discussion-panel>
              <umbfy-edit-reservation ?hidden=${this._tab !== "team" || !!this._focusResourceKey}></umbfy-edit-reservation>
              ${this._tab === "team" ? this.#renderTeamPulse(model) : nothing}
            </div>
          </section>
        </umb-popover-layout>
      </uui-popover-container>
    `;
  }

  #renderBadge() {
    const label = unreadBadge(this._unread);
    return label ? html`<uui-badge color="danger">${label}</uui-badge>` : nothing;
  }

  #renderAttentionDot(attention: HeaderAttention) {
    if (attention !== "conflict" && attention !== "remote" && attention !== "editing") {
      return nothing;
    }
    return html`<span
      class="attention-dot ${attention === "conflict" ? "danger" : "warning"}"
      aria-hidden="true"></span>`;
  }

  #renderConflict(model: TeamPulseViewModel) {
    return model.conflictMessage
          ? html`
              <section class="conflict" role="alert">
                <div class="conflict-row">
                  <uui-icon name="icon-alert"></uui-icon>
                  <div>
                    <div class="conflict-title">${model.conflictMessage}</div>
                    <div class="conflict-copy">
                      ${model.conflict?.state === "ConflictRisk"
                        ? "Your unsaved changes are still here."
                        : "Compare the latest saved changes before reloading."}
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
                    >Review changes</uui-button
                  >
                  <uui-button look="secondary" label="Dismiss" @click=${this.#dismissConflict}
                    >Dismiss</uui-button
                  >
                </div>
              </section>
            `
          : nothing;
  }

  #renderTeamPulse(model: TeamPulseViewModel) {
    return html`
      <div class="pulse" role="region" aria-label="Team">
        <header class="pulse-header">
          <div class="pulse-title">Team Pulse</div>
          <div class="pulse-count">${model.presenceStatusLabel}</div>
        </header>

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

      .trigger-inner {
        position: relative;
        display: inline-flex;
        align-items: center;
        gap: 0.15rem;
      }

      .trigger-inner uui-badge {
        position: absolute;
        left: 65%;
        bottom: 55%;
        pointer-events: none;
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
        width: min(435px, calc(100vw - 40px));
      }

      .collaboration-panel {
        display: flex;
        flex-direction: column;
        max-height: min(78vh, 720px);
        color: var(--uui-color-text);
      }

      /* The header app base enlarges every button for its icon. Only the trigger needs that. */
      .collaboration-panel uui-button {
        font-size: var(--uui-type-default-size);
      }

      .panel-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
        padding: 12px;
      }

      .collaboration-view-switcher {
        display: flex;
        flex-shrink: 0;
        margin: 0 12px 8px;
      }
      .collaboration-view-switcher uui-button {
        flex: 1 1 0;
        min-width: 0;
      }
      /* The header app base uses transparent primary buttons for the trigger.
         Restore native primary theme colors only on the active view button. */
      .collaboration-view-switcher uui-button[look="primary"] {
        --uui-button-background-color: var(--uui-color-default);
        --uui-button-background-color-hover: var(--uui-color-default-emphasis);
        --uui-button-contrast: var(--uui-color-default-contrast);
        --uui-button-contrast-hover: var(--uui-color-default-contrast);
        --uui-button-border-color: var(--uui-color-default);
      }
      .tab-label {
        display: inline-flex;
        align-items: center;
        gap: 5px;
        white-space: nowrap;
      }
      .tab-count {
        display: inline-grid;
        place-items: center;
        min-width: 18px;
        height: 18px;
        padding-inline: 4px;
        box-sizing: border-box;
        border-radius: 10px;
        font-size: var(--uui-type-small-size);
        background: var(--uui-color-surface-alt);
        color: var(--uui-color-text);
      }
      .unread-count {
        background: var(--uui-color-danger);
        color: var(--uui-color-danger-contrast);
      }
      .panel-body {
        overflow: auto;
        min-height: 0;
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
