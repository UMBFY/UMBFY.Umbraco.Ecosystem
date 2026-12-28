import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion, resourcePath, DiscussionApiError, type ResourceKind } from "../services/discussions-api.js";
import { collaborationRealtimeClient } from "../services/collaboration-realtime.client.js";
import { workspaceCulture } from "../services/resource-language.model.js";

interface Reservation {
  reservationId: string;
  ownerName: string;
  expiresUtc: string;
  isOwner: boolean;
  canRelease: boolean;
}

interface ReservationState {
  enabled: boolean;
  durationMinutes: number;
  autoRenew: boolean;
  reservation?: Reservation | null;
}

type Action = "acquire" | "renew" | "release";

/** Mounted for the lifetime of the header, including while its popover is closed. */
@customElement("umbfy-edit-reservation")
export class EditReservationElement extends UmbLitElement {
  @state() private _model?: ReservationState;
  @state() private _culture?: string | null;
  @state() private _error = "";
  @state() private _busy = false;
  #scope?: string;
  #timer?: ReturnType<typeof setInterval>;
  #request?: AbortController;
  #refreshing = false;
  #unsubscribe?: () => void;

  override connectedCallback(): void {
    super.connectedCallback();
    this.#timer = setInterval(() => void this.#refresh(), 10_000);
    this.#unsubscribe = collaborationRealtimeClient.onCurrentResourceAwarenessChange(() => void this.#refresh());
    void this.#refresh();
  }

  override disconnectedCallback(): void {
    clearInterval(this.#timer);
    this.#unsubscribe?.();
    this.#unsubscribe = undefined;
    this.#request?.abort();
    this.#request = undefined;
    this.#refreshing = false;
    this._busy = false;
    super.disconnectedCallback();
  }

  #current(): { kind: ResourceKind; key: string; scope: string; preferred?: string } | undefined {
    const resource = collaborationRealtimeClient.currentResourceKey;
    const match = /^(content|media):([0-9a-f-]{36})$/i.exec(resource ?? "");
    if (!match) return undefined;
    const kind = match[1].toLowerCase() as ResourceKind;
    const key = match[2].toLowerCase();
    const path = location.pathname;
    // The native route must still match the presence claim, including when navigation is in flight.
    const workspace = kind === "content" ? "document" : "media";
    if (!path.toLowerCase().includes("/workspace/" + workspace + "/edit/" + key + "/")) return undefined;
    const preferred = workspaceCulture(path, kind, key);
    return { kind, key, preferred, scope: kind + ":" + key + ":" + (preferred ?? "") };
  }

  async #refresh(): Promise<void> {
    const current = this.#current();
    if (this.#scope !== current?.scope) {
      this.#request?.abort();
      this.#request = undefined;
      this.#scope = current?.scope;
      this._model = undefined;
      this._culture = undefined;
      this._error = "";
      this._busy = false;
      this.#refreshing = false;
    }
    if (!current || this.#refreshing || this._busy || document.visibilityState === "hidden") return;
    this.#refreshing = true;
    const request = new AbortController();
    this.#request = request;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) return;
      const config = await auth.getOpenApiConfiguration();
      const base = resourcePath(current.kind, current.key);
      // The reservation endpoint validates the native route's culture. An ambiguous variant
      // has no lease, rather than silently targeting a different language.
      const culture = current.preferred ?? null;
      if (request.signal.aborted || current.scope !== this.#current()?.scope) return;
      const path = base + "/reservation" + (culture ? "?" + new URLSearchParams({ resourceCulture: culture }) : "");
      let model = await requestDiscussion<ReservationState>(config, path, "GET", undefined, request.signal);
      if (request.signal.aborted || current.scope !== this.#current()?.scope) return;
      const lease = model.reservation;
      // Only a visible, recently active native editing session can auto-renew its own lease.
      if (model.enabled && model.autoRenew && lease?.isOwner &&
          collaborationRealtimeClient.isRecentlyActiveEditor &&
          Date.parse(lease.expiresUtc) - Date.now() < Math.min(60_000, model.durationMinutes * 30_000)) {
        model = await requestDiscussion<ReservationState>(config, path, "POST",
          { action: "renew", reservationId: lease.reservationId }, request.signal);
      }
      if (request.signal.aborted || current.scope !== this.#current()?.scope) return;
      this._culture = culture;
      this._model = model;
      this._error = "";
    } catch (error) {
      if (request.signal.aborted || current.scope !== this.#current()?.scope) return;
      const wasEnabled = this._model?.enabled;
      this._model = undefined;
      this._error = wasEnabled && !(error instanceof DiscussionApiError && error.status === 404)
        ? "Reservation status unavailable. Editing is unaffected." : "";
    } finally {
      if (this.#request === request) {
        this.#request = undefined;
        this.#refreshing = false;
      }
    }
  }

  async #change(action: Action): Promise<void> {
    const current = this.#current();
    if (!current || current.scope !== this.#scope || this._culture === undefined || this._busy || !this._model?.enabled) return;
    const culture = this._culture;
    const lease = this._model.reservation;
    this.#request?.abort();
    this.#refreshing = false;
    const request = new AbortController();
    this.#request = request;
    this._busy = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) return;
      const config = await auth.getOpenApiConfiguration();
      if (request.signal.aborted || current.scope !== this.#current()?.scope) return;
      const path = resourcePath(current.kind, current.key) + "/reservation" +
        (culture ? "?" + new URLSearchParams({ resourceCulture: culture }) : "");
      const model = await requestDiscussion<ReservationState>(config, path, "POST",
        { action, reservationId: action === "acquire" ? null : lease?.reservationId }, request.signal);
      if (!request.signal.aborted && current.scope === this.#current()?.scope) this._model = model;
    } catch {
      if (!request.signal.aborted && current.scope === this.#current()?.scope) {
        this._model = undefined;
        this._error = "Reservation changed or is unavailable. Refreshing status; editing is unaffected.";
      }
    } finally {
      if (this.#request === request) {
        this.#request = undefined;
        this._busy = false;
        void this.#refresh();
      }
    }
  }

  override render() {
    if (this.#scope !== this.#current()?.scope || (!this._model?.enabled && !this._error)) return nothing;
    const lease = this._model?.reservation;
    return html`<section class="reservation" aria-label="Edit reservation">
      <strong>Edit reservation${this._culture ? " · " + this._culture : ""}</strong>
      ${this._error ? html`<div role="status">${this._error}</div>` : html`
        <div role="status">${lease ? (lease.isOwner ? "Reserved by you" : "Reserved by " + lease.ownerName) +
          " until " + new Date(lease.expiresUtc).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })
          : "Available to reserve for " + this._model?.durationMinutes + " minutes."}</div>
        <div class="actions">
          ${!lease ? html`<uui-button compact look="secondary" label="Reserve editing" ?disabled=${this._busy}
            @click=${() => void this.#change("acquire")}>Reserve editing</uui-button>` : nothing}
          ${lease?.isOwner ? html`<uui-button compact label="Extend reservation" ?disabled=${this._busy}
            @click=${() => void this.#change("renew")}>Extend</uui-button>` : nothing}
          ${lease?.canRelease ? html`<uui-button compact label="Release reservation" ?disabled=${this._busy}
            @click=${() => void this.#change("release")}>Release</uui-button>` : nothing}
        </div>
      `}
      <small>Advisory only. You can still edit, save and publish.</small>
    </section>`;
  }

  static override styles = css`
    :host([hidden]) { display: none; }
    .reservation { display: grid; gap: var(--uui-size-space-2); padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); }
    .actions { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-2); }
  `;
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-edit-reservation": EditReservationElement; }
}
