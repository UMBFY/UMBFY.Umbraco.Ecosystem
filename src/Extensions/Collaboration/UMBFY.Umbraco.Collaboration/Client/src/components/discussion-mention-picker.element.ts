import { css, html, customElement, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion } from "../services/discussions-api.js";

export interface DiscussionMention { key: string; displayName: string }

@customElement("umbfy-discussion-mention-picker")
export class DiscussionMentionPickerElement extends UmbLitElement {
  @property({ type: String }) path = "";
  @property({ attribute: false }) selected: DiscussionMention[] = [];
  @property({ type: Boolean }) disabled = false;
  @property({ type: String }) query = "";
  @property({ type: Boolean }) assignment = false;
  @property({ type: Boolean }) inline = false;
  @state() private _query = "";
  @state() private _results: DiscussionMention[] = [];
  @state() private _status = "";
  @state() private _loading = false;
  #request?: AbortController;

  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("path") || changed.has("query")) {
      this.#request?.abort();
      this._query = "";
      this._results = [];
      this._status = "";
      this._loading = false;
    }
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #search(): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._results = [];
    this._status = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const results = await requestDiscussion<DiscussionMention[]>(await auth.getOpenApiConfiguration(),
        this.path + "/mentions?search=" + encodeURIComponent(this._query.trim()) + (this.query ? "&" + this.query : ""), "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._results = results;
      this._status = results.length ? "" : "No matching editors with access.";
    } catch {
      if (!request.signal.aborted) this._status = "Could not search editors. Please retry.";
    } finally {
      if (!request.signal.aborted) this._loading = false;
    }
  }

  #change(selected: DiscussionMention[]): void {
    this.dispatchEvent(new CustomEvent("mentions-change", { detail: selected, bubbles: true, composed: true }));
  }

  #renderSearch() {
    return html`
        <div class="search">
          <uui-input label="Search editors by name" placeholder="Editor name" .value=${this._query}
            ?disabled=${this.disabled || this._loading}
            @input=${(event: Event) => { this._query = (event.target as HTMLInputElement).value; }}
            @keydown=${(event: KeyboardEvent) => { if (event.key === "Enter" && !this.disabled && !this._loading && this._query.trim().length >= 2 && this._query.trim().length <= 80) void this.#search(); }}></uui-input>
          <uui-button label="Search editors" ?disabled=${this.disabled || this._loading || this._query.trim().length < 2 || this._query.trim().length > 80}
            @click=${() => void this.#search()}>Search</uui-button>
        </div>
        <div role="status">${this._loading ? "Searching…" : this._status}</div>
        ${this._results.filter(item => !this.selected.some(selected => selected.key === item.key)).map(item => html`
          <uui-button label=${(this.assignment ? "Assign " : "Mention ") + item.displayName} ?disabled=${this.disabled || (!this.assignment && this.selected.length >= 10)}
            @click=${() => this.#change(this.assignment ? [item] : [...this.selected, item])}>${this.assignment ? "" : "@"}${item.displayName}</uui-button>
        `)}
    `;
  }
  override render() {
    return html`
      ${this.inline ? this.#renderSearch() : html`<details>
        <summary>${this.assignment ? "Assign to editor" : "Mention an editor"} ${this.selected.length ? "(" + this.selected.length + ")" : ""}</summary>
        ${this.#renderSearch()}
      </details>`}
      ${this.selected.map(item => html`
        <uui-button label=${(this.assignment ? "Remove assignee " : "Remove mention ") + item.displayName} ?disabled=${this.disabled}
          @click=${() => this.#change(this.selected.filter(selected => selected.key !== item.key))}>${this.assignment ? "" : "@"}${item.displayName} ×</uui-button>
      `)}
    `;
  }

  static override styles = css`
    :host { display: block; margin: 8px 0; }
    :host([inline]) { margin:0; }
    :host([inline]) .search { margin:0 0 6px; }
    summary { cursor: pointer; }
    .search { display: flex; gap: 8px; align-items: center; margin: 8px 0; }
    uui-input { flex: 1; min-width: 0; }
  `;
}
