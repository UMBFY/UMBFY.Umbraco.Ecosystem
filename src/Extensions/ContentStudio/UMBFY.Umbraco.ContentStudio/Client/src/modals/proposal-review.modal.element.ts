import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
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
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import type { ProposalReviewModalData, ProposalReviewModalValue } from "./proposal-review.modal.token.js";

@customElement("umbfy-content-studio-proposal-review-modal")
export class ContentStudioProposalReviewModalElement extends UmbModalBaseElement<
  ProposalReviewModalData,
  ProposalReviewModalValue
> {
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error?: ContentStudioRequestErrorKind | "conflict" | "stale";
  @state() private _message?: string;
  @state() private _proposal?: ProposalView;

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

  #close() {
    this.value = { closed: true };
    this.modalContext?.submit();
  }

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_proposalReviewTitle")}>
        ${this.#renderBody()}
        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.#close()}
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
      return html`<p role="alert">${this.localize.term(
        this._error === "forbidden" ? "contentStudio_statusForbidden" : "contentStudio_statusUnauthorized",
      )}</p>`;
    }
    if (!this._proposal) {
      return html`<p role="alert">${this.localize.term("contentStudio_statusFailed")}</p>`;
    }

    const proposal = this._proposal;
    const stale = proposal.state === "Stale";
    return html`
      <div class="header">
        <p>
          ${this.localize.term("contentStudio_proposalState")}: <strong>${proposal.state}</strong>
          · ${proposal.providerId} / ${proposal.modelId}
          · ${proposal.culture || this.localize.term("contentStudio_aiPreflightInvariant")}
        </p>
        ${stale
          ? html`<p class="warn" role="alert">${this.localize.term("contentStudio_proposalStale")}</p>`
          : nothing}
        ${this._message ? html`<p class="warn" role="alert">${this._message}</p>` : nothing}
        <p class="meta">${this.localize.term("contentStudio_proposalNoApply")}</p>
      </div>
      <div class="actions">
        <uui-button
          look="secondary"
          ?disabled=${this._busy || stale}
          @click=${() =>
            void this.#run(() =>
              acceptAllProposalItems(() => this.#authConfig(), proposal.id, proposal.revision),
            )}
          >${this.localize.term("contentStudio_proposalAcceptAll")}</uui-button
        >
        <uui-button
          look="secondary"
          color="danger"
          ?disabled=${this._busy || stale}
          @click=${() =>
            void this.#run(() => rejectProposal(() => this.#authConfig(), proposal.id, proposal.revision))}
          >${this.localize.term("contentStudio_proposalRejectAll")}</uui-button
        >
      </div>
      ${proposal.healthImpactNotes.length
        ? html`<section class="impact" aria-label=${this.localize.term("contentStudio_proposalHealthImpact")}>
            <h3>${this.localize.term("contentStudio_proposalHealthImpact")}</h3>
            <ul>
              ${proposal.healthImpactNotes.map((n) => html`<li>${n.note}</li>`)}
            </ul>
          </section>`
        : nothing}
      <div class="items">
        ${proposal.items.map((item) => this.#renderItem(proposal, item, stale))}
      </div>
    `;
  }

  #renderItem(proposal: ProposalView, item: ProposalItemView, stale: boolean) {
    const unsupported = !!item.unsupportedReason || item.itemState === "Unsupported";
    return html`
      <uui-box headline=${`${item.role} · ${item.propertyAlias}`}>
        ${unsupported
          ? html`<p role="status">${this.localize.term("contentStudio_proposalUnsupported")}: ${item.unsupportedReason}</p>`
          : nothing}
        <div class="diff">
          <div>
            <h4>${this.localize.term("contentStudio_proposalBefore")}</h4>
            <pre class="value">${proposalValueAsText(item.beforeValue)}</pre>
          </div>
          <div>
            <h4>${this.localize.term("contentStudio_proposalAfter")}</h4>
            <pre class="value">${proposalValueAsText(item.proposedValue)}</pre>
          </div>
        </div>
        ${item.rationale ? html`<p class="meta">${item.rationale}</p>` : nothing}
        ${unsupported || stale
          ? nothing
          : html`
              <div
                class="decision"
                role="radiogroup"
                aria-label=${this.localize.term("contentStudio_proposalDecision", item.propertyAlias)}
              >
                <label>
                  <input
                    type="radio"
                    name=${`decision-${item.id}`}
                    .checked=${item.itemState === "Accepted"}
                    ?disabled=${this._busy || !item.canAccept}
                    @change=${() =>
                      void this.#run(() =>
                        acceptProposalItem(
                          () => this.#authConfig(),
                          proposal.id,
                          item.id,
                          proposal.revision,
                        ),
                      )}
                  />
                  ${this.localize.term("contentStudio_proposalAccept")}
                </label>
                <label>
                  <input
                    type="radio"
                    name=${`decision-${item.id}`}
                    .checked=${item.itemState === "Rejected"}
                    ?disabled=${this._busy || !item.canReject}
                    @change=${() =>
                      void this.#run(() =>
                        rejectProposalItem(
                          () => this.#authConfig(),
                          proposal.id,
                          item.id,
                          proposal.revision,
                        ),
                      )}
                  />
                  ${this.localize.term("contentStudio_proposalReject")}
                </label>
                ${item.canClear
                  ? html`<uui-button
                      look="secondary"
                      compact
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
      .header,
      .actions,
      .impact,
      .items {
        padding: 0 var(--uui-size-layout-1) var(--uui-size-layout-1);
      }
      .actions {
        display: flex;
        gap: var(--uui-size-space-3);
        flex-wrap: wrap;
      }
      .diff {
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: var(--uui-size-space-4);
      }
      .value {
        white-space: pre-wrap;
        word-break: break-word;
        background: var(--uui-color-surface-alt);
        padding: var(--uui-size-space-3);
        margin: 0;
        font-family: inherit;
      }
      .decision {
        display: flex;
        gap: var(--uui-size-space-4);
        align-items: center;
        margin-top: var(--uui-size-space-3);
      }
      .meta {
        color: var(--uui-color-text-alt);
      }
      .warn {
        color: var(--uui-color-warning-standalone);
      }
      .status {
        display: flex;
        gap: var(--uui-size-space-3);
        align-items: center;
        padding: var(--uui-size-layout-1);
      }
      .items {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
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
