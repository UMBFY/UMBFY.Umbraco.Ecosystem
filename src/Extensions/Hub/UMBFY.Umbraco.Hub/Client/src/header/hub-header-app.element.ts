import { css, customElement, html, nothing, state, svg } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { attentionItems, formatChecked, type HubAttentionItem } from "../api/dashboard.js";
import { fetchHubNotifications, type HubAuthConfigProvider } from "../api/hub.api.js";
import {
  badgeLabel,
  headerAppLabel,
  headerAppState,
  localSeenStore,
  notificationKey,
  notificationPath,
  type HeaderAppState,
  UMBFY_HUB_OPEN_PACKAGE_EVENT,
} from "./header-app.model.js";
import { UMBFY_MARK_RING, UMBFY_MARK_U, UMBFY_MARK_VIEWBOX } from "./umbfy-mark.js";

const POPOVER_ID = "umbfy-hub-header-popover";
/** The caches behind the endpoint refresh on their own schedule; looking more often than this shows nothing new. */
const REFRESH_MS = 10 * 60 * 1000;

/**
 * The UMBFY mark in the backoffice header. Its badge counts updates (and those that need manual changes), security
 * fixes, package problems and licence problems this browser has not been shown yet; the popover lists them with a
 * link into the UMBFY section. Shown only to users who may open the UMBFY section (see the manifest's condition).
 */
@customElement("umbfy-hub-header-app")
export class UmbfyHubHeaderAppElement extends UmbLitElement {
  @state() private _items: HubAttentionItem[] = [];
  @state() private _state: HeaderAppState = { unseen: 0, hasDanger: false, attention: 0 };
  @state() private _checked?: string;
  @state() private _loading = true;
  @state() private _failed = false;

  #seen = localSeenStore();
  #getConfig?: HubAuthConfigProvider;
  #abort?: AbortController;
  #timer?: ReturnType<typeof setInterval>;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
    this.#timer = setInterval(() => {
      if (document.visibilityState === "visible") void this.#load();
    }, REFRESH_MS);
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    if (this.#timer) clearInterval(this.#timer);
    super.disconnectedCallback();
  }

  async #config(): Promise<HubAuthConfigProvider> {
    if (this.#getConfig) return this.#getConfig;
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    this.#getConfig = async () => auth.getOpenApiConfiguration();
    return this.#getConfig;
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    try {
      const data = await fetchHubNotifications(await this.#config(), this.#abort.signal);
      this._items = attentionItems(data.packages, data);
      // Only a real update check has a time worth showing; without one, say what the list covers instead.
      const checked = data.packages.find((p) => p.updateStatusAvailable !== false && p.updateStatus !== "Unavailable" && p.updateLastCheckedUtc);
      this._checked = formatChecked(checked?.updateLastCheckedUtc);
      this._failed = false;
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      // The header must never get in the way of editing: a failure only shows inside the popover.
      this._failed = true;
    } finally {
      this._loading = false;
      this._state = headerAppState(this._items, this.#seen.read());
    }
  }

  #onToggle = (event: Event & { newState?: string }): void => {
    if (event.newState !== "open") return;
    // Opening is "seeing": the badge clears, the items stay listed until they are dealt with.
    this.#seen.write(this._items.map(notificationKey));
    this._state = headerAppState(this._items, this.#seen.read());
    void this.#load();
  };

  #href(path: string): string {
    return new URL(path, document.baseURI).toString();
  }

  #close(): void {
    (this.shadowRoot?.getElementById(POPOVER_ID) as (HTMLElement & { hidePopover?: () => void }) | null)?.hidePopover?.();
  }

  #onItemClick(item: HubAttentionItem): void {
    if (item.packageId) {
      window.dispatchEvent(new CustomEvent(UMBFY_HUB_OPEN_PACKAGE_EVENT, { detail: { packageId: item.packageId } }));
    }
    this.#close();
  }

  override render() {
    const badge = badgeLabel(this._state.unseen);
    const tone = this._state.hasDanger ? "danger" : this._state.attention > 0 ? "warning" : "calm";
    return html`
      <uui-button
        class="trigger trigger--${tone}"
        look="primary"
        compact
        popovertarget=${POPOVER_ID}
        label=${headerAppLabel(this._state)}
        title=${headerAppLabel(this._state)}>
        <span class="mark" aria-hidden="true">
          <svg viewBox=${UMBFY_MARK_VIEWBOX} focusable="false">
            ${svg`<path class="ring" fill-rule="evenodd" d=${UMBFY_MARK_RING}></path><path class="u" fill-rule="evenodd" d=${UMBFY_MARK_U}></path>`}
          </svg>
        </span>
        ${badge ? html`<span class="badge badge--${this._state.hasDanger ? "danger" : "warning"}" aria-hidden="true">${badge}</span>` : nothing}
      </uui-button>
      <uui-popover-container id=${POPOVER_ID} placement="bottom-end" @toggle=${this.#onToggle}>
        <umb-popover-layout>
          <div class="panel">
            <header class="panel__head">
              <span class="panel__mark" aria-hidden="true">
                <svg viewBox=${UMBFY_MARK_VIEWBOX} focusable="false">
                  ${svg`<path class="ring" fill-rule="evenodd" d=${UMBFY_MARK_RING}></path><path class="u" fill-rule="evenodd" d=${UMBFY_MARK_U}></path>`}
                </svg>
              </span>
              <div>
                <strong>UMBFY</strong>
                <span class="panel__sub">${this._checked ?? "Updates, licences and package health"}</span>
              </div>
            </header>
            ${this.#renderBody()}
            <footer class="panel__foot">
              <uui-button look="primary" color="default" href=${this.#href("section/umbfy/view/overview")} label="Open UMBFY" @click=${() => this.#close()}>
                Open UMBFY
              </uui-button>
              <uui-button look="secondary" href=${this.#href("section/umbfy/view/packages")} label="All packages" @click=${() => this.#close()}>
                All packages
              </uui-button>
            </footer>
          </div>
        </umb-popover-layout>
      </uui-popover-container>
    `;
  }

  #renderBody() {
    if (this._loading) return html`<div class="panel__empty"><uui-loader-circle></uui-loader-circle></div>`;
    if (this._failed && this._items.length === 0) {
      return html`<p class="panel__empty" role="status">Could not check right now. Open UMBFY to see the details.</p>`;
    }
    if (this._items.length === 0) {
      return html`<p class="panel__empty panel__empty--good" role="status">
        <uui-icon name="icon-check" aria-hidden="true"></uui-icon> Everything is up to date. Nothing needs your attention.
      </p>`;
    }
    return html`<ul class="list" aria-label="Notifications">
      ${this._items.map(
        (item) => html`<li>
          <a class="item item--${item.tone}" href=${this.#href(notificationPath(item))} @click=${() => this.#onItemClick(item)}>
            <uui-icon name=${item.tone === "danger" ? "icon-alert" : item.tone === "warning" ? "icon-info" : "icon-link"} aria-hidden="true"></uui-icon>
            <span class="item__text">
              <strong>${item.title}</strong>
              <span>${item.detail}</span>
            </span>
            <uui-icon class="item__go" name="icon-arrow-right" aria-hidden="true"></uui-icon>
          </a>
        </li>`,
      )}
    </ul>`;
  }

  static override styles = css`
    :host {
      --umbfy-teal: #008f98;
      --umbfy-teal-dark: #00727a;
      --umbfy-navy: #071b30;
      display: inline-flex;
      align-items: center;
      position: relative;
    }

    /* Scoped to the trigger only: the buttons inside the popover keep Umbraco's own look. */
    .trigger {
      --uui-button-border-radius: 50%;
      --uui-button-background-color: var(--umbfy-teal);
      --uui-button-background-color-hover: var(--umbfy-teal-dark);
      --uui-button-contrast: #fff;
      --uui-button-contrast-hover: #fff;
      font-size: 16px;
      width: 36px;
      height: 36px;
      position: relative;
    }

    .mark {
      display: inline-flex;
      width: 18px;
      height: 20px;
    }

    .mark svg,
    .panel__mark svg {
      width: 100%;
      height: 100%;
      display: block;
    }

    .mark .ring,
    .mark .u {
      fill: currentColor;
    }

    .badge {
      position: absolute;
      top: -4px;
      right: -4px;
      min-width: 18px;
      height: 18px;
      padding: 0 5px;
      box-sizing: border-box;
      border-radius: 9px;
      font: 700 11px/18px var(--uui-font-family, system-ui, sans-serif);
      text-align: center;
      pointer-events: none;
      box-shadow: 0 0 0 2px var(--uui-color-header-surface, #1b264f);
    }

    .badge--danger {
      background: var(--uui-color-danger, #d42054);
      color: #fff;
    }

    .badge--warning {
      background: #f5c400;
      color: var(--umbfy-navy);
    }

    .panel {
      width: min(380px, calc(100vw - 32px));
      display: flex;
      flex-direction: column;
    }

    .panel__head {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3, 9px);
      padding: var(--uui-size-space-4, 12px) var(--uui-size-space-5, 18px);
      border-bottom: 1px solid var(--uui-color-divider, #e9e9eb);
    }

    .panel__head strong {
      display: block;
      font-size: 15px;
    }

    .panel__sub {
      color: var(--uui-color-text-alt, #68676b);
      font-size: 12px;
    }

    .panel__mark {
      width: 28px;
      height: 32px;
      flex: none;
    }

    .panel__mark .ring {
      fill: var(--umbfy-teal);
    }

    .panel__mark .u {
      fill: var(--umbfy-navy);
    }

    .list {
      list-style: none;
      margin: 0;
      padding: var(--uui-size-space-2, 6px) 0;
      max-height: min(60vh, 440px);
      overflow-y: auto;
    }

    .item {
      display: flex;
      gap: var(--uui-size-space-3, 9px);
      align-items: flex-start;
      padding: var(--uui-size-space-3, 9px) var(--uui-size-space-5, 18px);
      color: inherit;
      text-decoration: none;
      border-left: 3px solid transparent;
    }

    .item:hover,
    .item:focus-visible {
      background: var(--uui-color-surface-emphasis, #f3f3f5);
      outline: none;
    }

    .item:focus-visible {
      box-shadow: inset 0 0 0 2px var(--uui-color-focus, #3879ff);
    }

    .item--danger {
      border-left-color: var(--uui-color-danger, #d42054);
    }

    .item--danger > uui-icon:first-child {
      color: var(--uui-color-danger, #d42054);
    }

    .item--warning {
      border-left-color: #e0a800;
    }

    .item--warning > uui-icon:first-child {
      color: #b58600;
    }

    .item--default > uui-icon:first-child {
      color: var(--umbfy-teal);
    }

    .item > uui-icon:first-child {
      margin-top: 2px;
      flex: none;
    }

    .item__text {
      display: flex;
      flex-direction: column;
      gap: 2px;
      min-width: 0;
      flex: 1;
    }

    .item__text strong {
      font-size: 13px;
    }

    .item__text span {
      color: var(--uui-color-text-alt, #68676b);
      font-size: 12px;
      line-height: 1.4;
    }

    .item__go {
      align-self: center;
      opacity: 0.5;
      flex: none;
    }

    .panel__empty {
      margin: 0;
      padding: var(--uui-size-space-5, 18px);
      display: flex;
      gap: var(--uui-size-space-2, 6px);
      align-items: center;
      justify-content: center;
      color: var(--uui-color-text-alt, #68676b);
      font-size: 13px;
      text-align: center;
    }

    .panel__empty--good uui-icon {
      color: var(--uui-color-positive, #2bc37c);
    }

    .panel__foot {
      display: flex;
      gap: var(--uui-size-space-2, 6px);
      justify-content: flex-end;
      padding: var(--uui-size-space-3, 9px) var(--uui-size-space-5, 18px);
      border-top: 1px solid var(--uui-color-divider, #e9e9eb);
    }

    @media (forced-colors: active) {
      .badge {
        border: 1px solid CanvasText;
      }
    }
  `;
}

export default UmbfyHubHeaderAppElement;
export { UmbfyHubHeaderAppElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-header-app": UmbfyHubHeaderAppElement;
  }
}
