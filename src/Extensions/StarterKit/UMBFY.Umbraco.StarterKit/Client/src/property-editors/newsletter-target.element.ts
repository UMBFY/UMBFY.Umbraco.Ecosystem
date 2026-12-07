import { css, html, nothing, svg, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { serverErrorMessage } from "../api/starter-kit.api.js";
import {
  fetchMarketingProviders,
  hasInlineCredentials,
  parseTags,
  probeMarketingLists,
  toNewsletterTarget,
  type MarketingList,
  type MarketingProvider,
  type NewsletterTarget,
} from "../api/marketing.api.js";
import { editorStyles } from "../shared/styles.js";

/**
 * Newsletter: pick a tool (Mailchimp, Brevo, …), enter its API key in the backoffice, then choose a list.
 * Credentials are stored on the content value — appsettings is optional.
 */
@customElement("umbfy-sk-newsletter-target")
export class UmbfySkNewsletterTargetElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = toNewsletterTarget(raw);
  }

  public get value(): NewsletterTarget | undefined {
    const v = this._value;
    if (v.provider || v.connection || v.listId || v.apiKey) return v;
    return undefined;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: NewsletterTarget = toNewsletterTarget(null);
  @state() private _providers: MarketingProvider[] = [];
  @state() private _lists: MarketingList[] = [];
  @state() private _listMessage?: string | null;
  @state() private _loadingLists = false;
  @state() private _error?: string;
  @state() private _manual = false;
  @state() private _loaded = false;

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
      this._providers = await fetchMarketingProviders(this.#getConfig);
      this._loaded = true;
      if (hasInlineCredentials(this._value) && this._value.provider) {
        await this.#loadLists();
      }
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "Newsletter tools could not be loaded.";
      this._loaded = true;
    }
  }

  #set(next: Partial<NewsletterTarget>): void {
    if (this.readonly) return;
    this._value = { ...this._value, ...next };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #toggleProvider(id: string): void {
    if (this.readonly) return;
    const clearing = this._value.provider === id;
    this._value = {
      ...this._value,
      provider: clearing ? null : id,
      connection: clearing ? null : id,
      apiKey: clearing ? null : this._value.provider === id ? this._value.apiKey : null,
      url: clearing ? null : this._value.provider === id ? this._value.url : null,
      portalId: clearing ? null : this._value.provider === id ? this._value.portalId : null,
      secret: clearing ? null : this._value.provider === id ? this._value.secret : null,
      doubleOptInTemplateId: clearing ? null : this._value.provider === id ? this._value.doubleOptInTemplateId : null,
      listId: null,
      listName: null,
    };
    this._lists = [];
    this._listMessage = undefined;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #field(alias: string, value: string): void {
    const patch: Partial<NewsletterTarget> = { listId: null, listName: null };
    if (alias === "apiKey") patch.apiKey = value || null;
    else if (alias === "url") patch.url = value || null;
    else if (alias === "portalId") patch.portalId = value || null;
    else if (alias === "secret") patch.secret = value || null;
    else if (alias === "doubleOptInTemplateId") patch.doubleOptInTemplateId = value || null;
    this.#set(patch);
  }

  async #loadLists(): Promise<void> {
    if (!this.#getConfig || !this._value.provider) return;
    this._loadingLists = true;
    this._lists = [];
    this._listMessage = undefined;
    try {
      const result = await probeMarketingLists(this.#getConfig, {
        provider: this._value.provider,
        apiKey: this._value.apiKey,
        url: this._value.url,
        portalId: this._value.portalId,
        secret: this._value.secret,
        doubleOptInTemplateId: this._value.doubleOptInTemplateId,
      });
      this._lists = result.lists;
      this._listMessage = result.message;
      this._manual =
        result.lists.length === 0 ||
        (!!this._value.listId && !result.lists.some((l) => l.id === this._value.listId));
    } catch (error) {
      this._listMessage = serverErrorMessage(error) ?? "The lists could not be loaded. Enter the id yourself.";
      this._manual = true;
    } finally {
      this._loadingLists = false;
    }
  }

  #current(): MarketingProvider | undefined {
    return this._providers.find((p) => p.id === (this._value.provider ?? "").toLowerCase());
  }

  override render() {
    if (this._error) return html`<p class="error">${this._error}</p>`;
    if (!this._loaded) return html`<uui-loader-bar></uui-loader-bar>`;

    const current = this.#current();
    return html`
      <div class="sk-editor">
        <p class="sk-help">
          Pick a newsletter or CRM tool, enter its API key here, then choose a list. Nothing needs to be added to
          appsettings.
        </p>
        <div class="grid" role="group" aria-label="Newsletter tool">
          ${this._providers.map((provider) => {
            const checked = provider.id === this._value.provider;
            return html`
              <button
                type="button"
                role="checkbox"
                aria-checked=${checked ? "true" : "false"}
                class="card ${checked ? "is-selected" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#toggleProvider(provider.id)}
              >
                <span class="card-top">
                  <span class="mark" style="--np-accent:${provider.accent}" aria-hidden="true">${monogram(provider.id)}</span>
                  <span class="tick" aria-hidden="true">${checked ? checkSvg() : nothing}</span>
                </span>
                <strong>${provider.name}</strong>
                <span class="meta">${provider.help}</span>
              </button>
            `;
          })}
        </div>
        ${!this._value.provider
          ? html`<p class="sk-help tip">No tool selected — newsletter signup blocks stay hidden.</p>`
          : nothing}
        ${current ? this.#credentials(current) : nothing}
        ${current && hasInlineCredentials(this._value) ? this.#listPicker(current.listLabel) : nothing}
        ${current && hasInlineCredentials(this._value) ? this.#options(current) : nothing}
      </div>
    `;
  }

  #credentials(provider: MarketingProvider) {
    return html`
      <div class="creds">
        ${provider.fields.map((field) => {
          const value =
            field.alias === "apiKey"
              ? (this._value.apiKey ?? "")
              : field.alias === "url"
                ? (this._value.url ?? "")
                : field.alias === "portalId"
                  ? (this._value.portalId ?? "")
                  : field.alias === "secret"
                    ? (this._value.secret ?? "")
                    : field.alias === "doubleOptInTemplateId"
                      ? (this._value.doubleOptInTemplateId ?? "")
                      : "";
          return html`
            <label>
              <span>${field.label}${field.required ? "" : " (optional)"}</span>
              <input
                type=${field.inputType === "password" ? "password" : field.inputType === "url" ? "url" : "text"}
                autocomplete="off"
                .value=${value}
                ?disabled=${this.readonly}
                @change=${(e: Event) => this.#field(field.alias, (e.target as HTMLInputElement).value.trim())}
              />
              <span class="field-help">${field.help}</span>
            </label>
          `;
        })}
        <button
          type="button"
          class="load"
          ?disabled=${this.readonly || this._loadingLists}
          @click=${() => void this.#loadLists()}
        >
          ${this._loadingLists ? "Loading…" : `Load ${provider.listLabel.toLowerCase()}s`}
        </button>
      </div>
    `;
  }

  #listPicker(label: string) {
    if (this._loadingLists) return html`<uui-loader-bar></uui-loader-bar>`;
    return html`<div class="row">
      ${this._manual
        ? html`<label>
            <span>${label.toLowerCase().endsWith("name") ? label : `${label} id`}</span>
            <input
              type="text"
              .value=${this._value.listId ?? ""}
              ?disabled=${this.readonly}
              @change=${(e: Event) =>
                this.#set({ listId: (e.target as HTMLInputElement).value.trim() || null, listName: null })}
            />
          </label>`
        : html`<label>
            <span>${label}</span>
            <select
              ?disabled=${this.readonly}
              @change=${(e: Event) => {
                const id = (e.target as HTMLSelectElement).value;
                this.#set({ listId: id || null, listName: this._lists.find((l) => l.id === id)?.name ?? null });
              }}
            >
              <option value="" ?selected=${!this._value.listId}>Choose…</option>
              ${this._lists.map(
                (l) => html`<option value=${l.id} ?selected=${l.id === this._value.listId}>${l.name}</option>`,
              )}
            </select>
          </label>`}
      ${this._listMessage ? html`<p class="sk-help">${this._listMessage}</p>` : nothing}
      ${this._lists.length > 0
        ? html`<button type="button" class="link" ?disabled=${this.readonly} @click=${() => (this._manual = !this._manual)}>
            ${this._manual ? `Pick from the ${label.toLowerCase()}s` : "Enter an id instead"}
          </button>`
        : nothing}
    </div>`;
  }

  #options(provider: MarketingProvider) {
    const doi = provider.doubleOptIn;
    return html`
      <div class="row">
        ${doi === "on-request"
          ? html`<label class="check">
              <input
                type="checkbox"
                .checked=${this._value.doubleOptIn}
                ?disabled=${this.readonly}
                @change=${(e: Event) => this.#set({ doubleOptIn: (e.target as HTMLInputElement).checked })}
              />
              Send a confirmation email first (double opt-in, recommended in the EU)
            </label>`
          : html`<p class="sk-help">
              ${doi === "tool-settings"
                ? `Whether ${provider.name} sends a confirmation email is set on the ${provider.listLabel.toLowerCase()} in ${provider.name}.`
                : `${provider.name} adds subscribers straight away (no confirmation email through its API).`}
            </p>`}
      </div>
      <div class="row">
        <label>
          <span>Tags (optional)</span>
          <input
            type="text"
            placeholder="website, spring-campaign"
            .value=${(this._value.tags ?? []).join(", ")}
            ?disabled=${this.readonly}
            @change=${(e: Event) => this.#set({ tags: parseTags((e.target as HTMLInputElement).value) })}
          />
        </label>
        <p class="sk-help">Added to every subscriber from here, so you can see where they signed up.</p>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        padding: var(--uui-size-space-3);
        cursor: pointer;
        font: inherit;
        color: inherit;
        min-height: 7.5rem;
      }
      .card:hover {
        border-color: var(--uui-color-border-emphasis);
      }
      .card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .card-top {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
      }
      .mark {
        width: 2.25rem;
        height: 2.25rem;
        border-radius: 8px;
        display: grid;
        place-items: center;
        background: color-mix(in srgb, var(--np-accent) 18%, var(--uui-color-surface));
        color: var(--np-accent);
      }
      .mark svg {
        width: 1.2rem;
        height: 1.2rem;
        fill: currentColor;
      }
      .tick {
        width: 1.1rem;
        height: 1.1rem;
        border-radius: 4px;
        border: 1.5px solid var(--uui-color-border);
        display: grid;
        place-items: center;
        background: var(--uui-color-surface);
        color: var(--uui-color-selected-contrast, #fff);
      }
      .card.is-selected .tick {
        border-color: var(--uui-color-selected);
        background: var(--uui-color-selected);
      }
      .tick svg {
        width: 0.7rem;
        height: 0.7rem;
        fill: currentColor;
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        line-height: 1.35;
        flex: 1;
      }
      .creds,
      .row {
        display: grid;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }
      label {
        display: grid;
        gap: 4px;
      }
      label > span:first-child {
        font-weight: 600;
      }
      label.check {
        display: flex;
        gap: 8px;
        align-items: center;
      }
      .field-help {
        font-size: 12px;
        color: var(--uui-color-text-alt);
      }
      select,
      input[type="text"],
      input[type="password"],
      input[type="url"] {
        font: inherit;
        padding: 6px 8px;
        border: 1px solid var(--uui-color-border);
        border-radius: 6px;
        background: var(--uui-color-surface);
        color: inherit;
        max-width: 420px;
      }
      .load {
        justify-self: start;
        font: inherit;
        padding: 6px 12px;
        border-radius: 6px;
        border: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface-alt, var(--uui-color-surface));
        cursor: pointer;
      }
      .load:disabled {
        opacity: 0.6;
        cursor: default;
      }
      .error {
        color: var(--uui-color-danger);
      }
      .link {
        justify-self: start;
        background: none;
        border: 0;
        padding: 0;
        color: var(--uui-color-interactive);
        text-decoration: underline;
        cursor: pointer;
        font: inherit;
        font-size: 12px;
      }
      .tip {
        margin-top: var(--uui-size-space-3);
      }
    `,
  ];
}

function monogram(id: string) {
  if (id === "mailchimp") {
    return svg`<svg viewBox="0 0 24 24"><path d="M4 7h16v2H4V7Zm0 4h10v2H4v-2Zm0 4h16v2H4v-2Z"/></svg>`;
  }
  if (id === "brevo") {
    return svg`<svg viewBox="0 0 24 24"><path d="M4 6h11a5 5 0 0 1 0 10H9v4H6V6h-2Zm5 3v4h5a2 2 0 0 0 0-4H9Z"/></svg>`;
  }
  if (id === "hubspot") {
    return svg`<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="3"/><path d="M12 3v3M12 18v3M3 12h3M18 12h3M5.6 5.6l2.1 2.1M16.3 16.3l2.1 2.1M18.4 5.6l-2.1 2.1M7.7 16.3l-2.1 2.1"/></svg>`;
  }
  if (id === "webhook") {
    return svg`<svg viewBox="0 0 24 24"><path d="M7 14a4 4 0 1 1 3.5-5.9L12 10l1.5-1.9A4 4 0 1 1 17 14h-2a2 2 0 1 0-1.7-1H12.7A2 2 0 1 0 9 14H7Z"/></svg>`;
  }
  return svg`<svg viewBox="0 0 24 24"><path d="M4 6h16v2H4V6Zm0 5h16v2H4v-2Zm0 5h10v2H4v-2Z"/></svg>`;
}

function checkSvg() {
  return svg`<svg viewBox="0 0 16 16"><path d="M6.2 11.4 2.8 8l1.1-1.1 2.3 2.3 5-5L12.3 5.3 6.2 11.4Z"/></svg>`;
}

export default UmbfySkNewsletterTargetElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-newsletter-target": UmbfySkNewsletterTargetElement;
  }
}
