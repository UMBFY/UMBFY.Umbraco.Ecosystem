import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { formatContentStudioValidationError } from "../../api/content-studio-http.js";
import { cancelGenerationJob } from "../../api/content-studio-jobs.api.js";
import { fetchContentRequests, type ContentRequestState, type ContentRequestView } from "../../api/content-studio-requests.api.js";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import { DestinationRequestGate, documentEditorHref } from "../studio/studio-destination.shared.js";
import { announceRequestChange, isOpenRequest, languageName, onRequestChange, REQUEST_STATE_TERMS, requestAuth } from "./content-requests.shared.js";

const POLL_MS = 5000;

const STATE_COLORS: Partial<Record<ContentRequestState, "positive" | "warning" | "danger">> = {
  ready: "warning",
  applied: "positive",
  failed: "danger",
};

/** Requests with their state. Shows one page when a key is given, otherwise everything the person asked for. */
@customElement("umbfy-content-studio-request-list")
export class ContentStudioRequestListElement extends UmbLitElement {
  @property({ attribute: false })
  contentKey = "";

  @state()
  private _requests?: ContentRequestView[];

  @state()
  private _busy = false;

  @state()
  private _message?: string;

  #auth = requestAuth(this);
  #gate = new DestinationRequestGate();
  #timer?: ReturnType<typeof setTimeout>;
  #stopListening?: () => void;

  override connectedCallback() {
    super.connectedCallback();
    this.#stopListening = onRequestChange(() => void this.#load());
    if (this.hasUpdated) void this.#load();
  }

  override disconnectedCallback() {
    this.#stopListening?.();
    clearTimeout(this.#timer);
    this.#gate.abort();
    super.disconnectedCallback();
  }

  protected override willUpdate(changed: PropertyValues<this>) {
    if (changed.has("contentKey")) {
      this._requests = undefined;
      void this.#load();
    }
  }

  async #load() {
    clearTimeout(this.#timer);
    const request = this.#gate.begin();
    try {
      const requests = await fetchContentRequests(this.#auth, this.contentKey, request.signal);
      if (!request.isCurrent()) return;
      this._requests = this.contentKey ? requests : requests.filter((r) => r.background);
      this._message = undefined;
      if (requests.some(isOpenRequest)) this.#timer = setTimeout(() => void this.#load(), POLL_MS);
    } catch (error) {
      if (request.isCurrent()) this._message = this.#problem(error);
    }
  }

  #problem = (error: unknown) =>
    formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));

  async #review(request: ContentRequestView) {
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId: request.proposalId } })
      .onSubmit()
      .catch(() => undefined);
    announceRequestChange();
  }

  async #cancel(request: ContentRequestView) {
    this._busy = true;
    try {
      await cancelGenerationJob(this.#auth, request.jobId);
      announceRequestChange();
    } catch (error) {
      this._message = this.#problem(error);
    } finally {
      this._busy = false;
    }
  }

  #renderRequest(request: ContentRequestView) {
    const what = this.localize.term(
      request.kind === "translate" ? "contentStudio_requestKindTranslate" : "contentStudio_requestKindImprove",
    );
    const name = request.pageName || this.localize.term("contentStudio_requestPageGone");
    return html`<li data-testid="cs-request" data-state=${request.state}>
      <div class="what">
        ${this.contentKey || !request.pageName
          ? html`<strong>${this.contentKey ? what : name}</strong>`
          : html`<a href=${documentEditorHref(request.contentKey)}><strong>${name}</strong></a>`}
        <span class="muted" title=${request.aiName}>
          ${[this.contentKey ? "" : what, languageName(request.culture, this.localize.lang()), this.localize.date(request.createdUtc, { dateStyle: "medium", timeStyle: "short" }), request.switchedFrom.length ? "" : request.aiName]
            .filter(Boolean)
            .join(" · ")}
        </span>
        ${request.switchedFrom.length
          ? html`<span class="muted" data-testid="cs-request-switched"
              >${this.localize.term("contentStudio_requestSwitched", request.switchedFrom.join(", "), request.aiName)}</span
            >`
          : nothing}
        ${request.message ? html`<span class="problem">${request.message}</span>` : nothing}
      </div>
      <div class="state">
        ${request.highPriority && isOpenRequest(request)
          ? html`<uui-tag look="outline">${this.localize.term("contentStudio_requestUrgentTag")}</uui-tag>`
          : nothing}
        <uui-tag look="secondary" color=${STATE_COLORS[request.state] ?? "default"}>
          ${this.localize.term(request.stopping ? "contentStudio_requestStateStopping" : REQUEST_STATE_TERMS[request.state])}
        </uui-tag>
        ${request.state === "ready"
          ? html`<uui-button
              look="primary"
              label=${`${this.localize.term("contentStudio_requestReview")}: ${name}`}
              @click=${() => void this.#review(request)}
              >${this.localize.term("contentStudio_requestReview")}</uui-button
            >`
          : nothing}
        ${isOpenRequest(request) && request.mine && !request.stopping
          ? html`<uui-button
              look="secondary"
              ?disabled=${this._busy}
              label=${`${this.localize.term("contentStudio_pageContentCancel")}: ${name}`}
              @click=${() => void this.#cancel(request)}
              >${this.localize.term("contentStudio_pageContentCancel")}</uui-button
            >`
          : nothing}
      </div>
    </li>`;
  }

  override render() {
    return html`${this._message ? html`<p role="alert" class="problem">${this._message}</p>` : nothing}
    ${this._requests === undefined
      ? this._message
        ? nothing
        : html`<uui-loader></uui-loader>`
      : this._requests.length === 0
        ? html`<p class="muted" role="status">${this.localize.term("contentStudio_requestsEmpty")}</p>`
        : html`<ul>
            ${this._requests.map((r) => this.#renderRequest(r))}
          </ul>`}`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      ul {
        list-style: none;
        margin: 0;
        padding: 0;
      }
      li {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3) var(--uui-size-space-5);
        padding: var(--uui-size-space-4) 0;
      }
      li + li {
        border-top: 1px solid var(--uui-color-border);
      }
      .what {
        display: grid;
        gap: var(--uui-size-space-1);
        min-width: 0;
        overflow-wrap: anywhere;
      }
      .state {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
      }
      a {
        color: var(--uui-color-interactive);
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .problem {
        color: var(--uui-color-danger);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-request-list": ContentStudioRequestListElement;
  }
}
