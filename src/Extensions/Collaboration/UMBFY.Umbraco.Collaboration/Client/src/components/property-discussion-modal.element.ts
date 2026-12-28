import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion, resourcePath, type DiscussionPage, type DiscussionThread } from "../services/discussions-api.js";
import { discussionScopeLabel, discussionTargetLabel, fieldQuery, requestTypeLabel, statusLabel, type DiscussionBlock, type FieldContext, type PropertyTarget } from "../services/property-discussion.model.js";
import "./discussion-conversation.element.js";
import "./discussion-mention-picker.element.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";
import "./assignee-input.element.js";
import type { Assignee } from "../services/assignee-picker-modal.token.js";

@customElement("umbfy-property-discussion-modal")
export class PropertyDiscussionModal extends UmbModalBaseElement<FieldContext, { updated: boolean }> {
  @state() private _field?: PropertyTarget;
  @state() private _blocks: DiscussionBlock[] = [];
  @state() private _blockKey?: string;
  @state() private _threads: DiscussionThread[] = [];
  @state() private _selected?: string;
  @state() private _type: "note" | "change-request" = "note";
  @state() private _body = "";
  @state() private _editors: DiscussionMention[] = [];
  @state() private _assignee?: Assignee;
  @state() private _loading = true;
  @state() private _saving = false;
  @state() private _error = "";
  @state() private _skip = 0;
  @state() private _total = 0;
  #updated = false;
  #request?: AbortController;

  override connectedCallback(): void { super.connectedCallback(); this._blockKey = this.data?.blockKey; void this.#load(); }
  override disconnectedCallback(): void { this.#request?.abort(); super.disconnectedCallback(); }

  get #path(): string { return this.data ? resourcePath(this.data.resourceKind, this.data.resourceKey) : ""; }
  async #api<T>(path: string, method: "GET" | "POST" = "GET", body?: unknown, signal?: AbortSignal): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Not authenticated");
    return requestDiscussion<T>(await auth.getOpenApiConfiguration(), path, method, body, signal);
  }

  #selectBlock(key: string): void {
    if (this._loading || this._saving || this._body.trim()) return;
    this._blockKey = key || undefined;
    this._selected = undefined; this._field = undefined; this._threads = []; this._skip = 0;
    this._assignee = undefined; this._editors = [];
    void this.#load();
  }

  async #load(): Promise<void> {
    if (!this.data) return;
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    try {
      const query = new URLSearchParams({ alias: this.data.alias });
      if (this.data.culture) query.set("culture", this.data.culture);
      // Load the current authorized parent and its saved block choices, not the editor's unsaved value.
      const root = await this.#api<PropertyTarget>(this.#path + "/property?" + query, "GET", undefined, request.signal);
      const blocks = root.canSelectBlocks
        ? await this.#api<DiscussionBlock[]>(this.#path + "/blocks?" + query, "GET", undefined, request.signal)
        : [];
      if (request.signal.aborted) return;
      this._blocks = blocks;
      if (this._blockKey) query.set("blockKey", this._blockKey);
      const field = this._blockKey
        ? await this.#api<PropertyTarget>(this.#path + "/property?" + query, "GET", undefined, request.signal) : root;
      const listQuery = fieldQuery({ ...this.data, blockKey: this._blockKey });
      listQuery.set("skip", String(this._skip)); listQuery.set("take", "25");
      const page = await this.#api<DiscussionPage<DiscussionThread>>(this.#path + "?" + listQuery, "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._field = field;
      this._threads = page.items;
      this._total = page.total;
    } catch {
      if (!request.signal.aborted) {
        this._field = undefined; this._threads = []; this._selected = undefined;
        this._error = this._blockKey
          ? "This saved block is unavailable. Save the item or select another block."
          : "This field is unavailable. Save the item and language variant first, or check your access.";
      }
    } finally { if (!request.signal.aborted) this._loading = false; }
  }

  get #body(): string {
    return this._body.trim() + (this._type === "note" ? this._editors.map(e => " @" + e.displayName).join("") : "");
  }

  async #create(): Promise<void> {
    if (!this.data || !this._field || this._saving || this._loading || !this._body.trim() || this.#body.length > 4000 ||
        (this._type === "change-request" && !this._assignee)) return;
    this._saving = true;
    this._error = "";
    try {
      const thread = await this.#api<DiscussionThread>(this.#path, "POST", {
        body: this.#body, mentionedUserKeys: this._type === "note" ? this._editors.map(e => e.key) : [],
        property: { alias: this.data.alias, culture: this.data.culture, requestType: this._type, blockKey: this._field.blockKey ?? null, blockTypeKey: this._field.blockTypeKey ?? null,
          assigneeKey: this._type === "change-request" ? this._assignee?.key : null },
      });
      this.#updated = true;
      this._body = "";
      this._editors = [];
      this._assignee = undefined;
      this._skip = 0;
      await this.#load();
      if (this._field) this._selected = thread.threadKey;
    } catch { this._error = "Could not create the discussion. The selected editor or field may no longer be accessible."; }
    finally { this._saving = false; }
  }

  override render() {
    const field = this._field;
    const selected = this._threads.find(t => t.threadKey === this._selected);
    return html`<umb-body-layout headline=${this._blockKey ? "Block discussions" : "Field discussions"}>
      <div class="body">
        <div role="status" aria-live="polite">${this._error}</div>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${(field?.canSelectBlocks || this._blocks.length || this._blockKey) && !selected ? html`
          <uui-box headline="Discussion scope">
            <label for="collaboration-block">Choose a saved block or the whole field</label>
            <select id="collaboration-block" aria-label="Discussion scope" .value=${this._blockKey ?? ""}
              ?disabled=${this._loading || this._saving || !!this._body.trim()}
              @change=${(event: Event) => this.#selectBlock((event.target as HTMLSelectElement).value)}>
              <option value="" ?selected=${!this._blockKey}>Entire field</option>
              ${this._blocks.map(block => html`<option value=${block.key} ?selected=${block.key === this._blockKey}>${block.name}</option>`)}
            </select>
            ${!this._blocks.length && !this._loading ? html`<p>No saved blocks are available. Save the block editor before starting a block discussion.</p>` : nothing}
          </uui-box>` : nothing}
        ${field && this.data ? html`
          <header class="field"><uui-icon name="icon-chat"></uui-icon><div>
            <strong>${discussionTargetLabel(field)}</strong><p>${this.data.resourceName} · <span data-discussion-scope>${discussionScopeLabel(field)}</span></p>
          </div><uui-tag>${this._total} discussions</uui-tag></header>
          ${selected ? html`<uui-button label="Back to field discussions" @click=${() => { this._selected = undefined; void this.#load(); }}>
            <uui-icon name="icon-arrow-left"></uui-icon> Back to discussions</uui-button>
            <umbfy-discussion-conversation .target=${{ resourceKind: this.data.resourceKind, resourceKey: this.data.resourceKey,
              resourceName: this.data.resourceName, threadKey: selected.threadKey, property: selected.property }}
              @discussion-updated=${() => { this.#updated = true; }}></umbfy-discussion-conversation>
          ` : html`
            <uui-box headline="Existing discussions">
              ${this._threads.length === 0 && !this._loading ? html`<p>${field.blockKey ? "No discussions for this block." : "No discussions for this field."}</p>` : nothing}
              ${this._threads.map(thread => html`<button type="button" class="thread" @click=${() => { this._selected = thread.threadKey; }}>
                <span><strong>${requestTypeLabel(thread.property?.requestType ?? "note")}</strong><span class="preview">${thread.deleted ? "Removed discussion" : thread.body}</span>
                <small>${thread.authorName} · ${new Date(thread.updatedUtc).toLocaleString()}</small></span>
                <uui-tag color=${thread.resolved ? "positive" : thread.deleted ? "default" : "warning"}>${statusLabel(thread.deleted ? "removed" : thread.property?.status ?? "open")}</uui-tag>
              </button>`)}
              ${this._total > 25 ? html`<div class="buttons">
                <uui-button label="Previous field discussions" ?disabled=${this._skip === 0 || this._loading}
                  @click=${() => { this._skip -= 25; void this.#load(); }}>Previous</uui-button>
                <uui-button label="Next field discussions" ?disabled=${this._skip + 25 >= this._total || this._loading}
                  @click=${() => { this._skip += 25; void this.#load(); }}>Next</uui-button></div>` : nothing}
            </uui-box>
            <uui-box headline="New discussion">
              <div class="buttons" role="group" aria-label="Request type">
                ${(["note", "change-request"] as const).map(type => html`<uui-button label=${type === "note" ? "Add note" : "Request change"}
                  look=${this._type === type ? "primary" : "secondary"} aria-pressed=${this._type === type}
                  ?disabled=${this._saving} @click=${() => { this._type = type; this._editors = []; this._assignee = undefined; }}>
                  ${type === "note" ? "Add note" : "Request change"}</uui-button>`)}
              </div>
              <uui-textarea label="Field discussion message" maxlength="4000" .value=${this._body}
                placeholder=${this._type === "note" ? "Add feedback about this field…" : "Describe the content update needed…"}
                ?disabled=${this._saving} @input=${(e: Event) => { this._body = (e.target as HTMLInputElement).value; }}></uui-textarea>
              ${this._type === "change-request" ? html`<umbfy-assignee-input .path=${this.#path} .query=${fieldQuery(this.data).toString()}
                  .selected=${this._assignee} ?disabled=${this._saving}
                  @assignee-change=${(e: CustomEvent<Assignee | undefined>) => { this._assignee = e.detail; }}></umbfy-assignee-input>`
                : html`<umbfy-discussion-mention-picker .path=${this.#path} .query=${fieldQuery(this.data).toString()}
                  .selected=${this._editors} .disabled=${this._saving}
                  @mentions-change=${(e: CustomEvent<DiscussionMention[]>) => { this._editors = e.detail; }}></umbfy-discussion-mention-picker>`}
              <uui-button look="primary" label="Create field discussion" ?disabled=${this._saving || this._loading || !this._body.trim() || this.#body.length > 4000 || (this._type === "change-request" && !this._assignee)}
                @click=${() => void this.#create()}>${this._type === "note" ? "Post note" : "Send change request"}</uui-button>
            </uui-box>
          `}
        ` : nothing}
      </div>
      <uui-button slot="actions" label="Close field discussions" look="primary" @click=${() => {
        this.value = { updated: this.#updated }; this._submitModal();
      }}>Close</uui-button>
    </umb-body-layout>`;
  }

  static override styles = css`
    .body { display: grid; gap: 12px; padding: var(--uui-size-layout-1); }
    .field { display: flex; align-items: center; gap: 12px; padding: 14px; border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); border-radius: 8px; }
    .field div { flex: 1; min-width: 0; }
    .field strong { font-size: 1.1rem; overflow-wrap: anywhere; }
    .field p, small { color: var(--uui-color-text-alt); margin: 4px 0; }
    .thread { width: 100%; border: 0; border-bottom: 1px solid var(--uui-color-border); background: transparent;
      color: var(--uui-color-text); font: inherit; text-align: left; padding: 10px; display: flex; justify-content: space-between; align-items: center; gap: 8px; cursor: pointer; }
    .thread > span { min-width: 0; display: grid; gap: 4px; }
    .thread:hover, .thread:focus-visible { background: var(--uui-color-surface-alt); }
    .preview { overflow-wrap: anywhere; white-space: pre-wrap; }
    .buttons { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
    uui-textarea { width: 100%; }
    select { display: block; width: 100%; margin: 8px 0; min-height: 36px; font: inherit;
      color: var(--uui-color-text); background: var(--uui-color-surface);
      border: 1px solid var(--uui-color-border); border-radius: 4px; padding: 6px 8px; }
    select:focus-visible { outline: 2px solid var(--uui-color-focus); }

  `;
}
export default PropertyDiscussionModal;
export { PropertyDiscussionModal as element };
