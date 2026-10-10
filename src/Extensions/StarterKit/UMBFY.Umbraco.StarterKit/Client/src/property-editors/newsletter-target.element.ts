import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { serverErrorMessage } from "../api/starter-kit.api.js";
import {
  fetchMarketingConnections,
  fetchMarketingLists,
  parseTags,
  toNewsletterTarget,
  type MarketingConnection,
  type MarketingList,
  type NewsletterTarget,
} from "../api/marketing.api.js";

/**
 * Newsletter: choose a configured connection (Mailchimp, Brevo, HubSpot…), then one of its lists,
 * read live from the tool. API keys stay on the server; this editor only stores names and ids.
 */
@customElement("umbfy-sk-newsletter-target")
export class UmbfySkNewsletterTargetElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = toNewsletterTarget(raw);
  }

  public get value(): NewsletterTarget | undefined {
    return this._value.connection || this._value.listId ? this._value : undefined;
  }

  @state() private _value: NewsletterTarget = toNewsletterTarget(null);
  @state() private _connections?: MarketingConnection[];
  @state() private _lists: MarketingList[] = [];
  @state() private _listMessage?: string | null;
  @state() private _loadingLists = false;
  @state() private _error?: string;
  @state() private _manual = false;

  #getConfig?: StarterKitAuthConfigProvider;

  constructor() {
    super();
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
  }

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    try {
      this._connections = await fetchMarketingConnections(this.#getConfig);
      if (this._value.connection) await this.#loadLists(this._value.connection);
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The marketing connections could not be loaded.";
    }
  }

  async #loadLists(connection: string): Promise<void> {
    if (!this.#getConfig) return;
    this._loadingLists = true;
    this._lists = [];
    this._listMessage = undefined;
    try {
      const result = await fetchMarketingLists(this.#getConfig, connection);
      this._lists = result.lists;
      this._listMessage = result.message;
      this._manual = result.lists.length === 0 || (!!this._value.listId && !result.lists.some((l) => l.id === this._value.listId));
    } catch (error) {
      this._listMessage = serverErrorMessage(error) ?? "The lists could not be loaded. Enter the id yourself.";
      this._manual = true;
    } finally {
      this._loadingLists = false;
    }
  }

  #set(next: Partial<NewsletterTarget>): void {
    this._value = { ...this._value, ...next };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #chooseConnection(name: string): void {
    this.#set({ connection: name || null, listId: null, listName: null });
    if (name) void this.#loadLists(name);
    else this._lists = [];
  }

  #current(): MarketingConnection | undefined {
    return this._connections?.find((c) => c.name.toLowerCase() === (this._value.connection ?? "").toLowerCase());
  }

  override render() {
    if (this._error) return html`<p class="error">${this._error}</p>`;
    if (!this._connections) return html`<uui-loader-bar></uui-loader-bar>`;
    if (this._connections.length === 0) {
      return html`<p class="help">
        No newsletter or CRM tool is connected yet. A developer adds one in the website's configuration
        (<code>UMBFY:StarterKit:Marketing:Connections</code>), e.g. Mailchimp with its API key. It then appears here.
      </p>`;
    }

    const current = this.#current();
    const label = current?.listLabel ?? "List";
    return html`
      <div class="row">
        <label>
          <span>Tool</span>
          <select @change=${(e: Event) => this.#chooseConnection((e.target as HTMLSelectElement).value)}>
            <option value="" ?selected=${!this._value.connection}>None</option>
            ${this._connections.map(
              (c) => html`<option value=${c.name} ?selected=${c === current}>${c.displayName === c.providerName ? c.displayName : `${c.displayName} — ${c.providerName}`}${c.usable ? "" : " ⚠"}</option>`,
            )}
          </select>
        </label>
        ${this._value.connection && !current
          ? html`<p class="warn">"${this._value.connection}" is no longer configured on this server.</p>`
          : nothing}
        ${current && !current.usable ? html`<p class="warn">${current.problem}</p>` : nothing}
      </div>
      ${current?.usable ? this.#listPicker(label) : nothing}
      ${current?.usable ? this.#options(current) : nothing}
    `;
  }

  #listPicker(label: string) {
    if (this._loadingLists) return html`<uui-loader-bar></uui-loader-bar>`;
    return html`<div class="row">
      ${this._manual
        ? html`<label>
            <span>${label.toLowerCase().endsWith("name") ? label : `${label} id`}</span>
            <input type="text" .value=${this._value.listId ?? ""}
              @change=${(e: Event) => this.#set({ listId: (e.target as HTMLInputElement).value.trim() || null, listName: null })} />
          </label>`
        : html`<label>
            <span>${label}</span>
            <select @change=${(e: Event) => {
              const id = (e.target as HTMLSelectElement).value;
              this.#set({ listId: id || null, listName: this._lists.find((l) => l.id === id)?.name ?? null });
            }}>
              <option value="" ?selected=${!this._value.listId}>Choose…</option>
              ${this._lists.map((l) => html`<option value=${l.id} ?selected=${l.id === this._value.listId}>${l.name}</option>`)}
            </select>
          </label>`}
      ${this._listMessage ? html`<p class="help">${this._listMessage}</p>` : nothing}
      ${this._lists.length > 0
        ? html`<button type="button" class="link" @click=${() => (this._manual = !this._manual)}>
            ${this._manual ? `Pick from the ${label.toLowerCase()}s` : "Enter an id instead"}
          </button>`
        : nothing}
    </div>`;
  }

  #options(current: MarketingConnection) {
    const doi = current.doubleOptIn;
    return html`
      <div class="row">
        ${doi === "on-request"
          ? html`<label class="check">
              <input type="checkbox" .checked=${this._value.doubleOptIn}
                @change=${(e: Event) => this.#set({ doubleOptIn: (e.target as HTMLInputElement).checked })} />
              Send a confirmation email first (double opt-in, recommended in the EU)
            </label>`
          : html`<p class="help">
              ${doi === "tool-settings"
                ? `Whether ${current.providerName} sends a confirmation email is set on the ${current.listLabel.toLowerCase()} in ${current.providerName}.`
                : `${current.providerName} adds subscribers straight away (no confirmation email through its API).`}
            </p>`}
      </div>
      <div class="row">
        <label>
          <span>Tags (optional)</span>
          <input type="text" placeholder="website, spring-campaign" .value=${(this._value.tags ?? []).join(", ")}
            @change=${(e: Event) => this.#set({ tags: parseTags((e.target as HTMLInputElement).value) })} />
        </label>
        <p class="help">Added to every subscriber from here, so you can see where they signed up.</p>
      </div>
    `;
  }

  static override styles = css`
    :host { display: grid; gap: var(--uui-size-space-4); }
    .row { display: grid; gap: var(--uui-size-space-2); }
    label { display: grid; gap: 4px; }
    label > span { font-weight: 600; }
    label.check { display: flex; gap: 8px; align-items: center; }
    select, input[type="text"] { font: inherit; padding: 6px 8px; border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface); color: inherit; max-width: 420px; }
    .help { margin: 0; color: var(--uui-color-text-alt); font-size: 12px; }
    .warn { margin: 0; color: var(--uui-color-warning-standalone, var(--uui-color-danger)); }
    .error { color: var(--uui-color-danger); }
    .link { justify-self: start; background: none; border: 0; padding: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; font: inherit; font-size: 12px; }
  `;
}

export default UmbfySkNewsletterTargetElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-newsletter-target": UmbfySkNewsletterTargetElement;
  }
}
