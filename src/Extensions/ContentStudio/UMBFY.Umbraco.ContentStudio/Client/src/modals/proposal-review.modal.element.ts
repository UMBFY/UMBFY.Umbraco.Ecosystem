import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import {
  acceptAllProposalItems,
  acceptProposalItem,
  clearProposalItemDecision,
  fetchProposal,
  proposalValueAsText,
  rejectProposal,
  rejectProposalItem,
  type ProposalItemView,
  type ProposalView,
} from "../api/content-studio-proposals.api.js";
import {
  applyProposal,
  createApplyIdempotencyKey,
  fetchApplyHistory,
  fetchApplyPreflight,
  fetchRevertAvailability,
  revertApply,
  type ApplyOutcomeView,
  type RevertAvailabilityView,
} from "../api/content-studio-apply.api.js";
import {
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import type { ProposalReviewModalData, ProposalReviewModalValue } from "./proposal-review.modal.token.js";
import { CONTENT_STUDIO_APPLY_CONFIRM_MODAL } from "./apply-confirm.modal.token.js";
import { documentWorkspaceIsDirty, reloadDocumentWorkspace } from "../workspace/document-workspace-guard.js";
import { semanticRoleLabel } from "../components/studio/semantic-role-labels.js";
import "../components/studio/content-studio-page-composer.element.js";
import "../components/studio/content-studio-page-content.element.js";
import "../components/studio/content-studio-translation.element.js";

@customElement("umbfy-content-studio-proposal-review-modal")
export class ContentStudioProposalReviewModalElement extends UmbModalBaseElement<
  ProposalReviewModalData,
  ProposalReviewModalValue
> {
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error?: ContentStudioRequestErrorKind | "conflict" | "stale" | "gone";
  @state() private _message?: string;
  @state() private _succeeded = false;
  @state() private _proposal?: ProposalView;
  @state() private _applyHistory: ApplyOutcomeView[] = [];
  @state() private _revertAvailability?: RevertAvailabilityView;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #load(): Promise<void> {
    const id = this.data?.proposalId;
    if (!id) return;
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;
    try {
      this._proposal = await fetchProposal(() => this.#authConfig(), id, abort.signal);
      if (this._proposal.reviewKind) return;
      const history = await fetchApplyHistory(
        () => this.#authConfig(),
        { proposalId: id, take: 10 },
        abort.signal,
      );
      this._applyHistory = history.items;
      const latestApply = history.items.find((i) => i.kind === "Apply" && i.revertAvailable);
      this._revertAvailability = latestApply
        ? await fetchRevertAvailability(() => this.#authConfig(), latestApply.applyId, abort.signal)
        : undefined;
    } catch (error) {
      if (abort.signal.aborted) return;
      this._error = requestErrorKind(error);
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  async #run(action: () => Promise<ProposalView>): Promise<void> {
    this._busy = true;
    this._error = undefined;
    this._message = undefined;
    this._succeeded = false;
    try {
      this._proposal = await action();
    } catch (error) {
      if (error instanceof ContentStudioRequestError && error.status === 409) {
        this._error = "conflict";
        this._message = this.localize.term("contentStudio_proposalConflict");
        await this.#load();
      } else if (error instanceof ContentStudioRequestError && error.status === 403) {
        this._error = "forbidden";
      } else {
        this._error = requestErrorKind(error);
      }
    } finally {
      this._busy = false;
    }
  }

  async #applyToDraft(): Promise<void> {
    const proposal = this._proposal;
    if (!proposal) return;

    this._busy = true;
    this._error = undefined;
    this._message = undefined;
    this._succeeded = false;
    try {
      const dirty = await documentWorkspaceIsDirty((token) => this.getContext(token as never));
      const preflight = await fetchApplyPreflight(() => this.#authConfig(), proposal.id, proposal.revision);
      const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
      const confirm = await modalManager
        ?.open(this, CONTENT_STUDIO_APPLY_CONFIRM_MODAL, {
          data: {
            proposalId: proposal.id,
            contentKey: proposal.contentKey,
            culture: proposal.culture,
            acceptedCount: preflight.acceptedCount,
            conflicts: preflight.conflicts,
            blockingReason: dirty
              ? this.localize.term("contentStudio_applyWorkspaceDirty")
              : preflight.blockingReason,
            workspaceDirty: dirty,
          },
        })
        ?.onSubmit()
        .catch(() => undefined);

      if (!confirm?.confirmed || dirty || !preflight.canApply) {
        if (dirty) this._message = this.localize.term("contentStudio_applyWorkspaceDirty");
        return;
      }

      const outcome = await applyProposal(
        () => this.#authConfig(),
        proposal.id,
        proposal.revision,
        createApplyIdempotencyKey(proposal.id, proposal.revision),
      );

      if (outcome.bookkeepingIncomplete) {
        this._message = this.localize.term("contentStudio_applyBookkeepingIncomplete");
      } else {
        this._message = this.localize.term("contentStudio_applySuccess");
        this._succeeded = true;
      }

      await reloadDocumentWorkspace((token) => this.getContext(token as never));
      await this.#load();
    } catch (error) {
      if (error instanceof ContentStudioRequestError && error.status === 409) {
        this._error = "conflict";
        this._message = this.localize.term("contentStudio_proposalConflict");
        await this.#load();
      } else if (error instanceof ContentStudioRequestError && error.status === 403) {
        this._error = "forbidden";
      } else {
        this._error = requestErrorKind(error);
        this._message = this.localize.term("contentStudio_applyFailed");
      }
    } finally {
      this._busy = false;
    }
  }

  async #revertLatest(): Promise<void> {
    const apply = this._applyHistory.find((i) => i.kind === "Apply" && i.revertAvailable);
    if (!apply) return;

    this._busy = true;
    this._error = undefined;
    this._message = undefined;
    this._succeeded = false;
    try {
      const dirty = await documentWorkspaceIsDirty((token) => this.getContext(token as never));
      if (dirty) {
        this._message = this.localize.term("contentStudio_applyWorkspaceDirty");
        return;
      }

      const outcome = await revertApply(() => this.#authConfig(), apply.applyId);
      if (outcome.outcome === "PartialSuccess") {
        this._message = this.localize.term("contentStudio_revertPartialSuccess");
      } else {
        this._message = this.localize.term("contentStudio_revertSuccess");
        this._succeeded = true;
      }
      await reloadDocumentWorkspace((token) => this.getContext(token as never));
      await this.#load();
    } catch (error) {
      if (error instanceof ContentStudioRequestError && error.status === 410) {
        this._error = "gone";
        this._message = this.localize.term("contentStudio_revertExpired");
      } else if (error instanceof ContentStudioRequestError && error.status === 403) {
        this._error = "forbidden";
      } else {
        this._error = requestErrorKind(error);
      }
    } finally {
      this._busy = false;
    }
  }

  #close() {
    this.value = { closed: true };
    this.modalContext?.submit();
  }

  #proposalStateColor(state: string): "default" | "positive" | "warning" | "danger" {
    switch (state) {
      case "ReadyForReview":
        return "default";
      case "PartiallyAccepted":
        return "warning";
      case "Rejected":
        return "danger";
      case "Stale":
        return "warning";
      default:
        return "default";
    }
  }

  #proposalStateLabel(state: string): string {
    switch (state) {
      case "ReadyForReview":
        return this.localize.term("contentStudio_proposalStateReady");
      case "PartiallyAccepted":
        return this.localize.term("contentStudio_proposalStatePartial");
      case "Rejected":
        return this.localize.term("contentStudio_proposalStateRejected");
      case "Stale":
        return this.localize.term("contentStudio_proposalStateStale");
      case "Applied":
        return this.localize.term("contentStudio_proposalStateApplied");
      default:
        return state;
    }
  }

  #itemStateMeta(item: ProposalItemView): {
    label: string;
    color: "default" | "positive" | "warning" | "danger";
  } {
    if (item.unsupportedReason || item.itemState === "Unsupported") {
      return {
        label: this.localize.term("contentStudio_proposalItemUnsupported"),
        color: "warning",
      };
    }
    switch (item.itemState) {
      case "Accepted":
        return { label: this.localize.term("contentStudio_proposalItemAccepted"), color: "positive" };
      case "Rejected":
        return { label: this.localize.term("contentStudio_proposalItemRejected"), color: "danger" };
      case "Applied":
      case "RevertConflict":
        return { label: this.localize.term("contentStudio_applyHistorySaved"), color: "positive" };
      case "Reverted":
        return { label: this.localize.term("contentStudio_proposalItemReverted"), color: "default" };
      default:
        return { label: this.localize.term("contentStudio_proposalItemPending"), color: "default" };
    }
  }

  #decisionValue(item: ProposalItemView): string {
    if (item.itemState === "Accepted") return "accept";
    if (item.itemState === "Rejected") return "reject";
    return "";
  }

  async #onDecisionChange(proposal: ProposalView, item: ProposalItemView, event: Event): Promise<void> {
    const value = String((event.target as HTMLInputElement).value ?? "");
    if (value === "accept" && item.canAccept) {
      await this.#run(() =>
        acceptProposalItem(() => this.#authConfig(), proposal.id, item.id, proposal.revision),
      );
    } else if (value === "reject" && item.canReject) {
      await this.#run(() =>
        rejectProposalItem(() => this.#authConfig(), proposal.id, item.id, proposal.revision),
      );
    }
  }

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term(
        this._proposal?.reviewKind === "field-mapping"
          ? "contentStudio_proposalKindFieldMapping"
          : "contentStudio_proposalReviewTitle",
      )}>
        ${this.#renderBody()}
        <div slot="actions">
          <uui-button
            look="secondary"
            label=${this.localize.term("contentStudio_inventoryClose")}
            @click=${() => this.#close()}
            >${this.localize.term("contentStudio_inventoryClose")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  #renderBody() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle></uui-loader-circle>
        <span>${this.localize.term("contentStudio_statusLoading")}</span>
      </div>`;
    }
    if (this._error === "forbidden" || this._error === "unauthorized") {
      return html`<p class="pad" role="alert">${this.localize.term(
        this._error === "forbidden" ? "contentStudio_statusForbidden" : "contentStudio_statusUnauthorized",
      )}</p>`;
    }
    if (!this._proposal) {
      return html`<p class="pad" role="alert">${this.localize.term("contentStudio_statusFailed")}</p>`;
    }

    const proposal = this._proposal;
    if (proposal.reviewKind) return this.#renderOwnReview(proposal);
    const stale = proposal.state === "Stale";
    const acceptedCount = proposal.items.filter((i) => i.itemState === "Accepted").length;
    const decidable = proposal.state === "ReadyForReview" || proposal.state === "PartiallyAccepted";
    // The proposal keeps this state until it is saved, also when every text is accepted.
    const allAccepted =
      proposal.state === "PartiallyAccepted" && proposal.items.every((item) => item.itemState === "Accepted");
    const canApply =
      !stale &&
      decidable &&
      acceptedCount > 0;
    const latestApply = this._applyHistory.find((i) => i.kind === "Apply");
    const canRevert = !!latestApply?.revertAvailable && this._revertAvailability?.available;

    return html`
      <div class="layout">
        <div class="header-meta">
          <uui-tag look="secondary" color=${allAccepted ? "positive" : this.#proposalStateColor(proposal.state)}
            >${allAccepted ? this.localize.term("contentStudio_proposalItemAccepted") : this.#proposalStateLabel(proposal.state)}</uui-tag
          >
          <span class="meta"
            >${proposal.modelId} ·
            ${proposal.culture || this.localize.term("contentStudio_aiPreflightInvariant")}</span
          >
        </div>
        ${stale
          ? html`<uui-box>
              <p class="warn" role="alert">${this.localize.term("contentStudio_proposalStale")}</p>
            </uui-box>`
          : nothing}
        ${proposal.promptTemplateVersion?.includes("generation-v2")
          ? html`<uui-box>
              <p class="notice" role="note">
                ${this.localize.term("contentStudio_proposalBusinessContextReview")}
              </p>
            </uui-box>`
          : nothing}
        ${this._message ? html`<p class=${this._succeeded ? "ok" : "message"} role="status">${this._message}</p>` : nothing}
        ${decidable ? html`<p class="notice" role="note">${this.localize.term("contentStudio_applyDraftOnlyWarning")}</p>` : nothing}
        <div class="actions" role="toolbar" aria-label=${this.localize.term("contentStudio_proposalReviewTitle")}>
          ${decidable && !stale
            ? html`
                <uui-button
                  look="secondary"
                  label=${this.localize.term("contentStudio_proposalAcceptAll")}
                  ?disabled=${this._busy}
                  @click=${() =>
                    void this.#run(() =>
                      acceptAllProposalItems(() => this.#authConfig(), proposal.id, proposal.revision),
                    )}
                  >${this.localize.term("contentStudio_proposalAcceptAll")}</uui-button
                >
                <uui-button
                  look="secondary"
                  color="danger"
                  label=${this.localize.term("contentStudio_proposalRejectAll")}
                  ?disabled=${this._busy}
                  @click=${() =>
                    void this.#run(() => rejectProposal(() => this.#authConfig(), proposal.id, proposal.revision))}
                  >${this.localize.term("contentStudio_proposalRejectAll")}</uui-button
                >
                <uui-button
                  look="primary"
                  color="positive"
                  label=${this.localize.term("contentStudio_applyToDraft")}
                  ?disabled=${this._busy || !canApply}
                  @click=${() => void this.#applyToDraft()}
                  >${this.localize.term("contentStudio_applyToDraft")}</uui-button
                >
              `
            : nothing}
          ${canRevert
            ? html`<uui-button
                look="secondary"
                label=${this.localize.term("contentStudio_revertAction")}
                ?disabled=${this._busy}
                @click=${() => void this.#revertLatest()}
                >${this.localize.term("contentStudio_revertAction")}</uui-button
              >`
            : nothing}
        </div>
        ${this.#renderApplyHistory()}
        <div class="items">
          ${proposal.items.map((item) => this.#renderItem(proposal, item, decidable && !stale))}
        </div>
      </div>
    `;
  }

  /** Pages, translations and pictures have their own review, so work can be continued from the proposal list. */
  #renderOwnReview(proposal: ProposalView) {
    switch (proposal.reviewKind) {
      case "page-plan":
        return html`<umbfy-content-studio-page-composer .proposalId=${proposal.id}></umbfy-content-studio-page-composer>`;
      case "page-content":
        return html`<umbfy-content-studio-page-content .proposalId=${proposal.id}></umbfy-content-studio-page-content>`;
      case "page-text":
      case "translation":
        return html`<umbfy-content-studio-translation .proposalId=${proposal.id}></umbfy-content-studio-translation>`;
      case "field-mapping":
        return this.#renderFieldSetup(proposal);
      default:
        return html`<p>${this.localize.term("contentStudio_proposalPictureHint")}</p>`;
    }
  }

  /** The choices are in use already, and are changed on the page type. */
  #renderFieldSetup(proposal: ProposalView) {
    const chosen = proposal.items.filter((item) => item.proposedValue);
    if (chosen.length === 0) return html`<p>${this.localize.term("contentStudio_mappingsAiNothing")}</p>`;
    return html`<p>${this.localize.term("contentStudio_mappingsAiChosen")}</p>
      <ul>
        ${chosen.map((item) => html`<li>${item.proposedValue}</li>`)}
      </ul>`;
  }

  #renderApplyHistory() {
    if (!this._applyHistory.length && !this._revertAvailability) return nothing;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_applyHistoryTitle")}>
        ${this._applyHistory.map(
          (op) => html`<p class="meta">
            ${this.localize.term(
              op.outcome === "Failed"
                ? "contentStudio_applyHistoryFailed"
                : op.kind === "Revert"
                  ? "contentStudio_applyHistoryUndone"
                  : "contentStudio_applyHistorySaved",
            )}
            ${op.revertAvailable && op.revertAvailableUntilUtc
              ? html` · ${this.localize.term(
                  "contentStudio_applyHistoryUntil",
                  new Date(op.revertAvailableUntilUtc).toLocaleDateString(),
                )}`
              : nothing}
            ${op.bookkeepingIncomplete
              ? html` · ${this.localize.term("contentStudio_applyBookkeepingIncomplete")}`
              : nothing}
          </p>`,
        )}
        ${this._revertAvailability && !this._revertAvailability.available
          ? html`<p class="warn" role="status">
              ${this._revertAvailability.unavailableReason === "expired"
                ? this.localize.term("contentStudio_revertExpired")
                : this.localize.term("contentStudio_revertUnavailable")}
            </p>`
          : nothing}
        ${this._revertAvailability?.available && this._revertAvailability.fields?.some((f) => !f.eligible)
          ? html`<ul class="notes">
              ${this._revertAvailability.fields
                .filter((f) => !f.eligible)
                .map((f) => html`<li>${f.propertyAlias}: ${this.localize.term("contentStudio_revertConflicts")}</li>`)}
            </ul>`
          : nothing}
      </uui-box>
    `;
  }

  #fieldLabel(role: string, alias: string): string {
    const label = semanticRoleLabel((key) => this.localize.term(key), role);
    return label === role ? alias : label;
  }

  #renderItem(proposal: ProposalView, item: ProposalItemView, decidable: boolean) {
    const unsupported = !!item.unsupportedReason || item.itemState === "Unsupported";
    const stateMeta = this.#itemStateMeta(item);
    return html`
      <uui-box headline=${this.#fieldLabel(item.role, item.propertyAlias)}>
        <div class="item-status">
          <uui-tag look="secondary" color=${stateMeta.color}>${stateMeta.label}</uui-tag>
        </div>
        ${unsupported
          ? html`<p role="status">
              ${this.localize.term("contentStudio_proposalUnsupported")}: ${item.unsupportedReason}
            </p>`
          : nothing}
        <div class="diff">
          <div class="diff-col">
            <h4>${this.localize.term("contentStudio_proposalBefore")}</h4>
            <pre class="value">${proposalValueAsText(item.beforeValue)}</pre>
          </div>
          <div class="diff-col">
            <h4>${this.localize.term("contentStudio_proposalAfter")}</h4>
            <pre class="value">${proposalValueAsText(item.proposedValue)}</pre>
          </div>
        </div>
        ${item.rationale ? html`<p class="meta">${item.rationale}</p>` : nothing}
        ${unsupported || !decidable
          ? nothing
          : html`
              <div class="decision-row">
                <uui-radio-group
                  name=${`decision-${item.id}`}
                  .value=${this.#decisionValue(item)}
                  ?disabled=${this._busy}
                  aria-label=${this.localize.term("contentStudio_proposalDecision", item.propertyAlias)}
                  @change=${(e: Event) => void this.#onDecisionChange(proposal, item, e)}
                >
                  <uui-radio
                    value="accept"
                    label=${this.localize.term("contentStudio_proposalAccept")}
                    ?disabled=${this._busy || !item.canAccept}
                    >${this.localize.term("contentStudio_proposalAccept")}</uui-radio
                  >
                  <uui-radio
                    value="reject"
                    label=${this.localize.term("contentStudio_proposalReject")}
                    ?disabled=${this._busy || !item.canReject}
                    >${this.localize.term("contentStudio_proposalReject")}</uui-radio
                  >
                </uui-radio-group>
                ${item.canClear
                  ? html`<uui-button
                      look="secondary"
                      compact
                      label=${this.localize.term("contentStudio_proposalClear")}
                      ?disabled=${this._busy}
                      @click=${() =>
                        void this.#run(() =>
                          clearProposalItemDecision(
                            () => this.#authConfig(),
                            proposal.id,
                            item.id,
                            proposal.revision,
                          ),
                        )}
                      >${this.localize.term("contentStudio_proposalClear")}</uui-button
                    >`
                  : nothing}
              </div>
            `}
      </uui-box>
    `;
  }

  static override styles = [
    css`
      .layout {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: 0 var(--uui-size-layout-1) var(--uui-size-layout-1);
      }

      .pad {
        padding: var(--uui-size-layout-1);
      }

      .header-meta {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: center;
      }

      .actions {
        display: flex;
        gap: var(--uui-size-space-3);
        flex-wrap: wrap;
      }

      .items {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }

      .item-status {
        display: flex;
        margin-bottom: var(--uui-size-space-3);
      }

      .diff {
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: var(--uui-size-space-4);
      }

      .diff-col h4 {
        margin: 0 0 var(--uui-size-space-2);
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        color: var(--uui-color-text-alt);
        text-transform: uppercase;
        letter-spacing: 0.02em;
      }

      .value {
        white-space: pre-wrap;
        word-break: break-word;
        background: var(--uui-color-surface-alt);
        padding: var(--uui-size-space-3);
        margin: 0;
        font-family: inherit;
        min-height: var(--uui-size-layout-2);
      }

      .decision-row {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        align-items: center;
        margin-top: var(--uui-size-space-4);
      }

      .meta {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        margin: 0;
      }

      .notice {
        margin: 0;
        color: var(--uui-color-text-alt);
      }

      .warn,
      .message {
        margin: 0;
        color: var(--uui-color-warning-standalone);
      }

      .ok {
        margin: 0;
        color: var(--uui-color-positive);
        font-weight: 600;
      }

      .notes {
        margin: 0;
        padding-left: var(--uui-size-space-5);
      }

      .status {
        display: flex;
        gap: var(--uui-size-space-3);
        align-items: center;
        padding: var(--uui-size-layout-1);
      }

      @media (max-width: 720px) {
        .diff {
          grid-template-columns: 1fr;
        }
      }
    `,
  ];
}

export default ContentStudioProposalReviewModalElement;
export { ContentStudioProposalReviewModalElement as element };
