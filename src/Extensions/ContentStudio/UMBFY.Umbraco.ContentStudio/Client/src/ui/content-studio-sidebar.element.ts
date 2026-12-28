import { css, customElement, html, property, query } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/**
 * The sidebar that shows one item of a list or table. The screen renders it while an item is open and takes it away on
 * `sidebar-close`, so its content stays part of the screen: it follows changes at once and needs no window of its own.
 * It uses the dialog of the browser, which keeps the focus inside, closes with Escape and lies below Umbraco's own
 * windows when one is opened from here. Buttons go in the slot `actions`.
 */
@customElement("umbfy-content-studio-sidebar")
export class ContentStudioSidebarElement extends UmbLitElement {
  @property() headline = "";
  @property({ reflect: true }) size: "small" | "medium" | "large" = "medium";

  @query("dialog") private _dialog?: HTMLDialogElement;

  #opener?: HTMLElement;

  override connectedCallback(): void {
    super.connectedCallback();
    let active = document.activeElement;
    while (active?.shadowRoot?.activeElement) active = active.shadowRoot.activeElement;
    this.#opener = active instanceof HTMLElement ? active : undefined;
    if (this.hasUpdated) this.#open();
  }

  override disconnectedCallback(): void {
    super.disconnectedCallback();
    // The browser only gives the focus back when a dialog is closed, not when it is taken off the page.
    this._dialog?.close();
    if (this.#opener?.isConnected) this.#opener.focus();
  }

  override firstUpdated(): void {
    this.#open();
  }

  #open(): void {
    if (this._dialog && !this._dialog.open) this._dialog.showModal();
  }

  /** The screen decides: it may first ask what to do with answers that are not saved. */
  #close(): void {
    this.dispatchEvent(new CustomEvent("sidebar-close"));
  }

  override render() {
    return html`<dialog
      aria-labelledby="headline"
      data-testid="cs-sidebar"
      @cancel=${(e: Event) => {
        // Also a file picker inside the sidebar sends "cancel".
        if (e.target !== e.currentTarget) return;
        e.preventDefault();
        this.#close();
      }}
      @mousedown=${(e: Event) => {
        if (e.target === e.currentTarget) this.#close();
      }}
    >
      <div class="panel">
        <header>
          <h2 id="headline">${this.headline}</h2>
          <uui-button compact look="secondary" label=${this.localize.term("general_close")} data-testid="cs-sidebar-close" @click=${() => this.#close()}>
            <uui-icon name="icon-delete"></uui-icon>
          </uui-button>
        </header>
        <div class="body"><slot></slot></div>
        <footer>
          <slot name="actions"></slot>
          <uui-button look="secondary" label=${this.localize.term("general_close")} @click=${() => this.#close()}></uui-button>
        </footer>
      </div>
    </dialog>`;
  }

  static override styles = css`
    /* It may stand between two rows of a table, where it must take no room. */
    :host {
      display: contents;
    }

    dialog {
      box-sizing: border-box;
      width: min(50rem, calc(100vw - 2rem));
      height: 100dvh;
      max-width: none;
      max-height: none;
      margin: 0 0 0 auto;
      padding: 0;
      border: 0;
      background: var(--uui-color-background);
      color: var(--uui-color-text);
      box-shadow: var(--uui-shadow-depth-5);
    }

    :host([size="small"]) dialog {
      width: min(32rem, calc(100vw - 2rem));
    }

    :host([size="large"]) dialog {
      width: min(70rem, calc(100vw - 2rem));
    }

    dialog::backdrop {
      background: rgba(0, 0, 0, 0.5);
    }

    @media (prefers-reduced-motion: no-preference) {
      dialog[open] {
        animation: slide-in 200ms ease-out;
      }
    }

    @keyframes slide-in {
      from {
        transform: translateX(4rem);
        opacity: 0;
      }
    }

    .panel {
      display: flex;
      flex-direction: column;
      height: 100%;
    }

    header,
    footer {
      display: flex;
      flex: none;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-4) var(--uui-size-space-5);
      background: var(--uui-color-surface);
    }

    header {
      justify-content: space-between;
      border-bottom: 1px solid var(--uui-color-divider-standalone);
    }

    footer {
      flex-wrap: wrap;
      justify-content: flex-end;
      border-top: 1px solid var(--uui-color-divider-standalone);
    }

    h2 {
      margin: 0;
      overflow-wrap: anywhere;
      font-size: var(--uui-type-h5-size);
      line-height: 1.3;
    }

    .body {
      flex: 1;
      overflow-y: auto;
      padding: var(--uui-size-space-5);
      overscroll-behavior: contain;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-sidebar": ContentStudioSidebarElement;
  }
}
