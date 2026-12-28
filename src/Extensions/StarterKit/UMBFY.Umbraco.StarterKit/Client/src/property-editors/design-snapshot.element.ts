import { css, html, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/**
 * Design Snapshot (ADR-0020): shows the design the theme's own tabs compile to, and nothing more. The tabs are
 * the editing surface; this value is derived on save, so it is read-only here — there is no second editable copy
 * of a theme's design. It never dispatches a change event.
 */
@customElement("umbfy-sk-design-snapshot")
export class UmbfySkDesignSnapshotElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(value: unknown) {
    this._text = format(value);
  }

  public get value(): unknown {
    return undefined;
  }

  @state() private _text = "";
  @state() private _open = false;

  override render() {
    if (this._text.length === 0) {
      return html`<p class="hint">
        Nothing compiled yet. Save the theme and the tabs above compile into this snapshot.
      </p>`;
    }

    return html`
      <p class="hint">
        Read-only. The tabs above are where a theme is designed; this is what they compile to, written each time
        the theme is saved.
      </p>
      <uui-button
        look="secondary"
        compact
        label=${this._open ? "Hide the compiled design" : "Show the compiled design"}
        @click=${() => (this._open = !this._open)}
      ></uui-button>
      ${this._open ? html`<pre>${this._text}</pre>` : ""}
    `;
  }

  static override styles = [
    css`
      :host {
        display: block;
      }
      .hint {
        margin: 0 0 var(--uui-size-space-3) 0;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }
      pre {
        margin: var(--uui-size-space-3) 0 0 0;
        padding: var(--uui-size-space-4);
        max-height: 24rem;
        overflow: auto;
        background: var(--uui-color-surface-alt);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        font-size: var(--uui-type-small-size);
        white-space: pre-wrap;
        word-break: break-word;
      }
    `,
  ];
}

export default UmbfySkDesignSnapshotElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-design-snapshot": UmbfySkDesignSnapshotElement;
  }
}

/** The stored value is JSON text; show it indented, and fall back to the raw text when it will not parse. */
function format(value: unknown): string {
  if (value === null || value === undefined) {
    return "";
  }

  if (typeof value === "object") {
    return JSON.stringify(value, null, 2);
  }

  const text = String(value).trim();
  if (text.length === 0) {
    return "";
  }

  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text;
  }
}
