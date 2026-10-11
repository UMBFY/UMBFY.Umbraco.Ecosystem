import { css, html, nothing, state, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { parseChoices, setChoice, type ChoiceCatalog, type ChoiceValue } from "../shared/choices.js";

/** A labelled option in a group: a choice from the catalog, or an on/off switch. */
export interface ChoiceOption {
  option: string;
  label: string;
  help?: string;
  toggle?: boolean;
}

export interface ChoiceGroup {
  title: string;
  help?: string;
  options: ChoiceOption[];
}

/**
 * Shared editor for "fine-tune a preset with fixed choices" values (Header Design, Menu Design).
 * Every option starts on Default (removed from the value), so an untouched value keeps the preset or
 * theme exactly as designed. Subclasses provide the catalog, groups and Default descriptions.
 */
export abstract class UmbfyChoiceDesignerElement extends UmbLitElement {
  protected abstract readonly catalog: ChoiceCatalog;
  protected abstract readonly groups: ChoiceGroup[];
  protected abstract readonly intro: TemplateResult;

  /** What Default means for an option (e.g. the preset's value). */
  protected abstract defaultLabel(option: string): string;

  @state() protected _value: ChoiceValue = {};

  public set value(raw: unknown) {
    this._value = parseChoices(raw, this.catalog);
  }

  public get value(): ChoiceValue | undefined {
    return Object.keys(this._value).length ? this._value : undefined;
  }

  protected set(option: string, value: string | boolean | null): void {
    this._value = setChoice(this._value, option, value);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    return html`
      <div class="cd-head">
        <p class="cd-help">${this.intro}</p>
        ${Object.keys(this._value).length
          ? html`<button type="button" class="cd-link" @click=${() => { this._value = {}; this.dispatchEvent(new UmbChangeEvent()); }}>Reset all to default</button>`
          : nothing}
      </div>
      ${this.groups.map((group, i) => html`
        <details class="cd-group" ?open=${i === 0 || group.options.some((o) => this._value[o.option] != null)}>
          <summary>${group.title}${group.help ? html` <span class="cd-help">${group.help}</span>` : nothing}</summary>
          ${group.options.map((o) => (o.toggle ? this.#toggle(o) : this.#choice(o)))}
        </details>`)}
    `;
  }

  #choice({ option, label, help }: ChoiceOption): TemplateResult {
    const value = this._value[option] ?? null;
    const id = `cd-${option}`;
    const fallback = this.defaultLabel(option);
    return html`<div class="cd-field">
      <span class="cd-label" id=${id}>${label}</span>
      ${help ? html`<span class="cd-help">${help}</span>` : nothing}
      <div class="cd-tiles" role="group" aria-labelledby=${id}>
        <button type="button" class="cd-tile cd-tile--default" aria-pressed=${value == null}
          aria-label=${`Default: ${fallback}`} @click=${() => this.set(option, null)}>
          Default <span class="cd-help" aria-hidden="true">${fallback}</span>
        </button>
        ${(this.catalog[option] ?? []).map(([choice, name]) => html`<button type="button" class="cd-tile" aria-pressed=${value === choice}
          @click=${() => this.set(option, choice)}>${name}</button>`)}
      </div>
    </div>`;
  }

  #toggle({ option, label, help }: ChoiceOption): TemplateResult {
    const on = this._value[option] === true;
    return html`<label class="cd-check">
      <input type="checkbox" .checked=${on} @change=${(e: Event) => this.set(option, (e.target as HTMLInputElement).checked ? true : null)} />
      <span><span class="cd-label">${label}</span>${help ? html`<span class="cd-help">${help}</span>` : nothing}</span>
    </label>`;
  }

  static override styles = css`
    :host { display: block; font-family: var(--uui-font-family), sans-serif; }
    .cd-head { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; margin-bottom: 8px; }
    .cd-help { display: block; color: var(--uui-color-text-alt); font-size: 12px; font-weight: 400; }
    summary .cd-help { display: inline; }
    .cd-link { background: none; border: 0; padding: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; font: inherit; }
    .cd-group { border: 1px solid var(--uui-color-border); border-radius: 8px; padding: 8px 12px; margin-bottom: 8px; }
    summary { cursor: pointer; font-weight: 700; padding: 4px 0; }
    .cd-field { display: grid; gap: 4px; margin: 10px 0; }
    .cd-label { font-weight: 600; }
    .cd-tiles { display: flex; flex-wrap: wrap; gap: 6px; }
    .cd-tile {
      font: inherit; font-size: 13px; padding: 6px 12px; border: 1px solid var(--uui-color-border); border-radius: 999px;
      background: var(--uui-color-surface); color: inherit; cursor: pointer; display: inline-flex; gap: 6px; align-items: baseline;
    }
    .cd-tile[aria-pressed="true"] { background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: var(--uui-color-selected); }
    .cd-tile[aria-pressed="true"] .cd-help { color: inherit; opacity: .85; }
    .cd-tile--default .cd-help { display: inline; font-size: 11px; }
    .cd-tile:focus-visible, .cd-link:focus-visible, summary:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .cd-check { display: flex; gap: 8px; align-items: flex-start; margin: 10px 0; }
  `;
}
