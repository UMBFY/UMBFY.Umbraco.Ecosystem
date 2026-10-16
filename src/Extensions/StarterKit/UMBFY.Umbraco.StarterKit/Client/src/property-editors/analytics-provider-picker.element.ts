import { html, css, svg, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";
import {
  analyticsProviderCatalog,
  describeAnalyticsProvider,
  isNoneAnalyticsLabel,
} from "../shared/analytics-providers.js";

/**
 * Toggleable Analytics provider cards. Same DropDown.Flexible storage (string array of labels).
 * Empty array = no analytics (no explicit "None" option). Click again to clear.
 */
@customElement("umbfy-sk-analytics-provider-picker")
export class UmbfySkAnalyticsProviderPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    const label = readLabel(raw);
    this._selected = label && !isNoneAnalyticsLabel(label) ? label : undefined;
  }

  public get value(): string[] {
    return this._selected ? [this._selected] : [];
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    const items = config?.getValueByAlias<unknown>("items");
    this._items = Array.isArray(items)
      ? items
          .map((i) => (typeof i === "string" ? i : (i as { value?: string })?.value))
          .filter((i): i is string => typeof i === "string" && i.length > 0)
      : [];
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _items: string[] = [];
  @state() private _selected?: string;

  #toggle(label: string): void {
    if (this.readonly) return;
    this._selected = this._selected === label ? undefined : label;
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const catalog = analyticsProviderCatalog(this._items);
    if (catalog.length === 0) {
      return html`<p class="sk-help">No analytics providers are configured.</p>`;
    }

    const active =
      this._selected && catalog.some((p) => p.label === this._selected)
        ? describeAnalyticsProvider(this._selected)
        : undefined;

    return html`
      <div class="sk-editor">
        <p class="sk-help">
          Pick a tool to load, or leave none selected. Tools that set cookies only run after a visitor accepts;
          Plausible is cookieless and loads straight away.
        </p>
        <div class="grid" role="group" aria-label="Analytics provider">
          ${catalog.map((provider) => {
            const checked = provider.label === this._selected;
            return html`
              <button
                type="button"
                role="checkbox"
                aria-checked=${checked ? "true" : "false"}
                class="card ${checked ? "is-selected" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#toggle(provider.label)}
              >
                <span class="card-top">
                  <span class="mark" style="--ap-accent:${provider.accent}" aria-hidden="true">
                    ${monogram(provider.label)}
                  </span>
                  <span class="tick" aria-hidden="true">${checked ? checkSvg() : emptyCheckSvg()}</span>
                </span>
                <strong>${provider.title}</strong>
                <span class="meta">${provider.help}</span>
                ${provider.needsConsent
                  ? html`<span class="badge">Needs consent</span>`
                  : html`<span class="badge badge--ok">Cookieless</span>`}
              </button>
            `;
          })}
        </div>
        ${active?.idHint
          ? html`<p class="sk-help tip">Analytics ID example: <code>${active.idHint}</code></p>`
          : html`<p class="sk-help tip">No provider selected — analytics stays off.</p>`}
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(9.75rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        align-items: stretch;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        padding: var(--uui-size-space-4) var(--uui-size-space-3);
        cursor: pointer;
        font: inherit;
        color: inherit;
        min-height: 8.5rem;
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
        align-items: flex-start;
        justify-content: space-between;
        gap: 0.5rem;
        margin-bottom: 0.15rem;
      }
      .mark {
        width: 2.5rem;
        height: 2.5rem;
        border-radius: 8px;
        display: grid;
        place-items: center;
        background: color-mix(in srgb, var(--ap-accent) 14%, var(--uui-color-surface));
        color: var(--ap-accent);
      }
      .mark svg {
        width: 1.35rem;
        height: 1.35rem;
        fill: currentColor;
      }
      .tick {
        width: 1.15rem;
        height: 1.15rem;
        border-radius: 4px;
        border: 1.5px solid var(--uui-color-border);
        display: grid;
        place-items: center;
        flex-shrink: 0;
        background: var(--uui-color-surface);
        color: var(--uui-color-selected);
      }
      .card.is-selected .tick {
        border-color: var(--uui-color-selected);
        background: var(--uui-color-selected);
        color: var(--uui-color-selected-contrast, #fff);
      }
      .tick svg {
        width: 0.75rem;
        height: 0.75rem;
        fill: currentColor;
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        line-height: 1.35;
        flex: 1;
      }
      .badge {
        align-self: flex-start;
        font-size: 10.5px;
        font-weight: 600;
        letter-spacing: 0.02em;
        padding: 2px 7px;
        border-radius: 6px;
        background: color-mix(in srgb, var(--uui-color-warning) 16%, transparent);
        color: var(--uui-color-warning, #a16207);
      }
      .badge--ok {
        background: color-mix(in srgb, var(--uui-color-positive) 14%, transparent);
        color: var(--uui-color-positive, #15803d);
      }
      .tip {
        margin-top: var(--uui-size-space-3);
      }
      .tip code {
        font-size: 0.85em;
      }
    `,
  ];
}

function monogram(label: string) {
  const lower = label.toLowerCase();
  if (lower.includes("analytics")) {
    return svg`<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 19h16v2H2V3h2v16Zm4-2H6V9h2v8Zm4 0h-2V5h2v12Zm4 0h-2v-6h2v6Zm4 0h-2V7h2v10Z"/></svg>`;
  }
  if (lower.includes("tag manager")) {
    return svg`<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21.4 11.6 12.4 2.6A2 2 0 0 0 11 2H4a2 2 0 0 0-2 2v7a2 2 0 0 0 .6 1.4l9 9a2 2 0 0 0 2.8 0l7-7a2 2 0 0 0 0-2.8ZM6.5 8A1.5 1.5 0 1 1 8 6.5 1.5 1.5 0 0 1 6.5 8Z"/></svg>`;
  }
  if (lower.includes("plausible")) {
    return svg`<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 18h2.2l1.5-4.2L10.5 18h2.1l2.8-7.5L17.5 18H20l-3.2-12h-2.3L12 12.8 9.5 6H7.2L4 18Zm14.5-14a1.5 1.5 0 1 1 0 3 1.5 1.5 0 0 1 0-3Z"/></svg>`;
  }
  if (lower.includes("matomo")) {
    return svg`<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 2a10 10 0 1 0 10 10h-10V2Zm2 0v8h8a8 8 0 0 0-8-8Z"/></svg>`;
  }
  return svg`<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8"/></svg>`;
}

function checkSvg() {
  return svg`<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6.2 11.4 2.8 8l1.1-1.1 2.3 2.3 5-5L12.3 5.3 6.2 11.4Z"/></svg>`;
}

function emptyCheckSvg() {
  return nothing;
}

function readLabel(raw: unknown): string | undefined {
  if (Array.isArray(raw)) {
    return typeof raw[0] === "string" ? raw[0] : undefined;
  }
  if (typeof raw === "string" && raw.length > 0) {
    return raw.startsWith("[") ? safeFirst(raw) : raw;
  }
  return undefined;
}

function safeFirst(json: string): string | undefined {
  try {
    const parsed = JSON.parse(json) as unknown;
    return Array.isArray(parsed) && typeof parsed[0] === "string" ? parsed[0] : undefined;
  } catch {
    return undefined;
  }
}

export default UmbfySkAnalyticsProviderPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-analytics-provider-picker": UmbfySkAnalyticsProviderPickerElement;
  }
}
