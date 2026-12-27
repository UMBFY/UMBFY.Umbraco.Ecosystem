import { css, html, nothing, customElement, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion, resourcePath, type DiscussionThread } from "../services/discussions-api.js";
import type { DiscussionCreateData, DiscussionCreateValue } from "../services/discussion-create-modal.token.js";
import { isResourceCultureReady, languageOptionLabel, resourceCultureQuery, selectResourceCulture, type ResourceLanguages } from "../services/resource-language.model.js";
import "./discussion-mention-picker.element.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";

@customElement("umbfy-discussion-create-modal")
export class DiscussionCreateModalElement extends UmbModalBaseElement<DiscussionCreateData, DiscussionCreateValue> {
  @state() private _languages?: ResourceLanguages;
  @state() private _culture?: string | null;
  @state() private _body = "";
  @state() private _mentions: DiscussionMention[] = [];
  @state() private _loading = false;
  @state() private _saving = false;
  @state() private _error = "";
  #request?: AbortController;

  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("data") && this.data) void this.#load();
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    const data = this.data;
    if (!data) return;
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._languages = undefined;
    this._culture = undefined;
    this._mentions = [];
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const languages = await requestDiscussion<ResourceLanguages>(await auth.getOpenApiConfiguration(),
        resourcePath(data.resource.kind, data.resource.key) + "/languages", "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._languages = languages;
      this._culture = selectResourceCulture(languages, data.initialCulture);
    } catch {
      if (!request.signal.aborted) this._error = "Could not load available languages. Try again.";
    } finally { if (!request.signal.aborted) this._loading = false; }
  }

  get #postedBody(): string {
    return this._body + this._mentions.map(item => " @" + item.displayName).join("");
  }

  get #ready(): boolean { return isResourceCultureReady(this._languages, this._culture); }

  async #save(): Promise<void> {
    const data = this.data;
    if (!data || this._saving || !this.#ready || !this._body.trim() || this.#postedBody.length > 4000) return;
    this._saving = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const thread = await requestDiscussion<DiscussionThread>(await auth.getOpenApiConfiguration(),
        resourcePath(data.resource.kind, data.resource.key), "POST",
        { body: this.#postedBody, mentionedUserKeys: this._mentions.map(item => item.key), resourceCulture: this._culture ?? null });
      if (!this.isConnected) return;
      this.value = { threadKey: thread.threadKey, resourceCulture: thread.resourceCulture };
      this._submitModal();
    } catch {
      if (this.isConnected) this._error = "Could not create the discussion. Check the selected language and editor access.";
    } finally { this._saving = false; }
  }

  override render() {
    if (!this.data) return nothing;
    const { resource } = this.data;
    return html`<umb-body-layout headline="New discussion">
      <div class="body">
        <p>Start a discussion about this ${resource.kind === "content" ? "content" : "media"} item.</p>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._languages?.isVariant ? html`<label>Language
          <select aria-label="New discussion language" .value=${this._culture ?? ""} ?disabled=${this._saving || !this._languages.cultures.length}
            @change=${(event: Event) => {
              const value = (event.target as HTMLSelectElement).value;
              this._culture = this._languages?.cultures.includes(value) ? value : undefined;
              this._mentions = [];
            }}>
            <option value="">Choose language</option>
            ${this._languages.cultures.map(culture => html`<option value=${culture} ?selected=${culture === this._culture}>${languageOptionLabel(culture)}</option>`)}
          </select></label>${!this._languages.cultures.length ? html`<p>No saved language is available to you.</p>` : nothing}` : nothing}
        <label>Message<uui-textarea label="Start a discussion" placeholder="What would you like to discuss?" maxlength="4000"
          .value=${this._body} ?disabled=${this._saving || !this.#ready}
          @input=${(event: Event) => { this._body = (event.target as HTMLInputElement).value; }}></uui-textarea></label>
        ${this.#ready ? html`<umbfy-discussion-mention-picker .path=${resourcePath(resource.kind, resource.key)}
          .selected=${this._mentions} .query=${resourceCultureQuery(this._culture)} ?disabled=${this._saving}
          @mentions-change=${(event: CustomEvent<DiscussionMention[]>) => { this._mentions = event.detail; }}></umbfy-discussion-mention-picker>` : nothing}
        <div role="status" aria-live="polite">${this._error}</div>
        ${!this._loading && !this._languages ? html`<uui-button label="Retry languages" @click=${() => void this.#load()}>Retry</uui-button>` : nothing}
      </div>
      <uui-button slot="actions" label="Cancel discussion" ?disabled=${this._saving} @click=${() => this._rejectModal()}>Cancel</uui-button>
      <uui-button slot="actions" look="primary" label="Post discussion" ?disabled=${this._saving || !this.#ready || !this._body.trim() || this.#postedBody.length > 4000}
        @click=${() => void this.#save()}>Start discussion</uui-button>
    </umb-body-layout>`;
  }

  static override styles = css`
    .body { display: grid; gap: 16px; padding: var(--uui-size-space-4); }
    p { margin: 0; }
    label { display: grid; gap: 6px; font-weight: 600; }
    uui-textarea { width: 100%; }
    select { padding: 8px; font: inherit; color: var(--uui-color-text); background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 4px; }
  `;
}
export default DiscussionCreateModalElement;
export { DiscussionCreateModalElement as element };
