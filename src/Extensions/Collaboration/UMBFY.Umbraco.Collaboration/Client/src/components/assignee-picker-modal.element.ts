import { css, html, nothing, customElement, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion } from "../services/discussions-api.js";
import type { Assignee, AssigneePage, AssigneePickerModalData, AssigneePickerModalValue } from "../services/assignee-picker-modal.token.js";
import { appendAssignees, assigneesPath, userGroupsLabel } from "../services/assignee-picker.model.js";

const SEARCH_DELAY = 300;

@customElement("umbfy-assignee-picker-modal")
export class AssigneePickerModalElement extends UmbModalBaseElement<AssigneePickerModalData, AssigneePickerModalValue> {
  @state() private _search = "";
  @state() private _items: Assignee[] = [];
  @state() private _next: string | null = null;
  @state() private _truncated = false;
  @state() private _selected?: Assignee;
  @state() private _loading = true;
  @state() private _error = false;
  #request?: AbortController;
  #timer?: number;

  override connectedCallback(): void {
    super.connectedCallback();
    this._selected = this.data?.selected;
    void this.#load();
  }
  override disconnectedCallback(): void {
    window.clearTimeout(this.#timer);
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #load(after?: string | null): Promise<void> {
    if (!this.data) return;
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = false;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const page = await requestDiscussion<AssigneePage>(await auth.getOpenApiConfiguration(),
        assigneesPath(this.data.path, this.data.query, this._search, after), "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._items = after ? appendAssignees(this._items, page.items) : page.items;
      this._next = page.next;
      this._truncated = page.truncated;
    } catch {
      if (request.signal.aborted) return;
      this._error = true;
      if (!after) { this._items = []; this._next = null; this._truncated = false; }
    } finally { if (!request.signal.aborted) this._loading = false; }
  }

  #searchChanged(event: Event): void {
    this._search = (event.target as HTMLInputElement).value;
    // An older answer must not replace the list while the new search is waiting.
    this.#request?.abort();
    this._loading = true;
    window.clearTimeout(this.#timer);
    this.#timer = window.setTimeout(() => void this.#load(), SEARCH_DELAY);
  }

  #choose(): void {
    if (!this._selected) return;
    this.value = { assignee: this._selected };
    this._submitModal();
  }

  get #status(): string {
    if (this._loading) return "Loading users…";
    if (this._error) return "Could not load users.";
    if (this._truncated) return "Not all users are listed. Search by name to find others.";
    return this._items.length ? "" : this._search.trim() ? "No matching users with access to this item." : "No other users have access to this item.";
  }

  override render() {
    return html`<umb-body-layout headline="Select assignee">
      <div class="body">
        <uui-input type="search" label="Search users by name" placeholder="Type to search…" maxlength="80" .value=${this._search}
          @input=${this.#searchChanged}><uui-icon name="icon-search" slot="prepend"></uui-icon></uui-input>
        <uui-box>
          ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
          <uui-ref-list>
            ${repeat(this._items, item => item.key, item => html`<uui-ref-node-user name=${item.displayName} detail=${userGroupsLabel(item)}
              selectable select-only ?selected=${item.key === this._selected?.key}
              @selected=${() => { this._selected = item; }}
              @deselected=${() => { if (this._selected?.key === item.key) this._selected = undefined; }}></uui-ref-node-user>`)}
          </uui-ref-list>
          <div role="status" aria-live="polite">${this.#status}</div>
          ${this._error && !this._loading ? html`<uui-button look="secondary" label="Retry" @click=${() => void this.#load(this._next)}></uui-button>` : nothing}
          ${this._next && !this._loading && !this._error ? html`<uui-button look="secondary" label="Load more users"
            @click=${() => void this.#load(this._next)}>Load more</uui-button>` : nothing}
        </uui-box>
      </div>
      <uui-button slot="actions" label="Close user picker" @click=${() => this._rejectModal()}>Close</uui-button>
      <uui-button slot="actions" look="primary" color="positive" label="Choose assignee" ?disabled=${!this._selected}
        @click=${() => this.#choose()}>Choose</uui-button>
    </umb-body-layout>`;
  }

  static override styles = css`
    .body { display: grid; gap: 16px; }
    uui-input { width: 100%; }
    uui-input uui-icon { padding-left: 8px; }
    [role=status]:not(:empty) { padding: 8px 0; color: var(--uui-color-text-alt); }
  `;
}
export default AssigneePickerModalElement;
export { AssigneePickerModalElement as element };
