import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbHeaderAppButtonElement } from "@umbraco-cms/backoffice/components";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT, type UmbNotificationHandler } from "@umbraco-cms/backoffice/notification";
import { fetchContentRequests, type ContentRequestView } from "../../api/content-studio-requests.api.js";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import { CONTENT_STUDIO_REQUESTS_MODAL } from "../../modals/content-requests.modal.token.js";
import { DestinationRequestGate } from "../studio/studio-destination.shared.js";
import { announceRequestChange, endedSince, isOpenRequest, languageName, onRequestChange, requestAuth } from "./content-requests.shared.js";
import { REQUEST_NOTIFICATION_ELEMENT, type RequestNotificationData } from "./content-studio-request-notification.element.js";

const POLL_MS = 10_000;
const MESSAGE_MS = 20_000;

/**
 * Follows the person's own background requests from anywhere in the backoffice: an icon with the number of results to
 * review, and a message when one is ready. Asks the server regularly only while there is work in progress.
 */
@customElement("umbfy-content-studio-requests-header-app")
export class ContentStudioRequestsHeaderAppElement extends UmbHeaderAppButtonElement {
  @state()
  private _requests: ContentRequestView[] = [];

  #auth = requestAuth(this);
  #gate = new DestinationRequestGate();
  #timer?: ReturnType<typeof setTimeout>;
  #stopListening?: () => void;
  #news: ContentRequestView[] = [];
  #notification?: UmbNotificationHandler;

  override connectedCallback() {
    super.connectedCallback();
    this.#stopListening = onRequestChange(() => void this.#load());
    document.addEventListener("visibilitychange", this.#onVisible);
    void this.#load();
  }

  override disconnectedCallback() {
    this.#stopListening?.();
    document.removeEventListener("visibilitychange", this.#onVisible);
    clearTimeout(this.#timer);
    this.#gate.abort();
    super.disconnectedCallback();
  }

  #onVisible = () => {
    if (document.hidden) clearTimeout(this.#timer);
    else void this.#load();
  };

  async #load() {
    clearTimeout(this.#timer);
    const request = this.#gate.begin();
    try {
      const all = await fetchContentRequests(this.#auth, undefined, request.signal);
      if (!request.isCurrent()) return;
      const requests = all.filter((r) => r.background);
      const ended = endedSince(this._requests, requests);
      this._requests = requests;
      if (ended.length) await this.#tell(ended);
    } catch {
      // Somebody without access to content sees no icon. Any other fault must not disturb the work in the backoffice:
      // the next look comes with the next change, or when the person returns to this window.
      if (request.isCurrent() && !this._requests.some(isOpenRequest)) this._requests = [];
    }

    if (request.isCurrent() && !document.hidden && this._requests.some(isOpenRequest))
      this.#timer = setTimeout(() => void this.#load(), POLL_MS);
  }

  /** One message that counts up, instead of one for every page of a large request. */
  async #tell(ended: ContentRequestView[]) {
    const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
    if (!notifications) return;
    this.#news = [...ended, ...this.#news];
    const news = this.#news;
    const ready = news.filter((r) => r.state === "ready");
    const single = news.length === 1 ? news[0] : undefined;
    const data: RequestNotificationData = {
      message: single
        ? this.localize.term(
            single.state === "ready" ? "contentStudio_requestNewsReady" : "contentStudio_requestNewsFailed",
            [single.pageName, languageName(single.culture, this.localize.lang())].filter(Boolean).join(" · "),
          )
        : [
            ready.length ? this.localize.term("contentStudio_requestNewsReady", ready.length) : "",
            news.length > ready.length ? this.localize.term("contentStudio_requestNewsFailed", news.length - ready.length) : "",
          ]
            .filter(Boolean)
            .join(". "),
      action: this.localize.term(single?.state === "ready" ? "contentStudio_requestReview" : "contentStudio_requestsShow"),
      open: () => void (single?.state === "ready" ? this.#review(single) : this.#open()),
    };
    this.#notification?.close();
    const handler = notifications.peek(ready.length ? "positive" : "warning", {
      elementName: REQUEST_NOTIFICATION_ELEMENT,
      duration: MESSAGE_MS,
      data: data as never,
    });
    this.#notification = handler;
    void handler.onClose().then(() => {
      if (this.#notification !== handler) return;
      this.#notification = undefined;
      this.#news = [];
    });
  }

  async #review(request: ContentRequestView) {
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId: request.proposalId } })
      .onSubmit()
      .catch(() => undefined);
    announceRequestChange();
  }

  #open = async () => {
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_REQUESTS_MODAL)
      .onSubmit()
      .catch(() => undefined);
  };

  override render() {
    if (!this._requests.length) return nothing as never;
    const ready = this._requests.filter((r) => r.state === "ready").length;
    const label = this.localize.term("contentStudio_requestsHeader", ready);
    return html`<uui-button
      compact
      look="primary"
      data-testid="cs-requests-header"
      label=${label}
      title=${label}
      @click=${this.#open}
    >
      <uui-icon name="icon-wand"></uui-icon>
      ${ready ? html`<uui-badge color="danger" look="primary">${ready > 9 ? "9+" : ready}</uui-badge>` : nothing}
    </uui-button>`;
  }

  static override styles = [
    ...UmbHeaderAppButtonElement.styles,
    css`
      uui-button {
        position: relative;
      }
    `,
  ];
}

export default ContentStudioRequestsHeaderAppElement;
export { ContentStudioRequestsHeaderAppElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-requests-header-app": ContentStudioRequestsHeaderAppElement;
  }
}
