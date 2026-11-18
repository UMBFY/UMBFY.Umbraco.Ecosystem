import { css, html, nothing, state, type CSSResultGroup, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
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

  protected set(option: string, value: string | boolean | number | null): void {
    this._value = setChoice(this._value, option, value);
    this.dispatchEvent(new UmbChangeEvent());
  }

  /** A small picture of a choice (null: Default), shown on its tile; undefined keeps the tile a text chip. */
  protected optionVisual(_option: string, _value: string | null): TemplateResult | undefined {
    return undefined;
  }

  /** Hide options that do not apply yet (e.g. timing without an animation). */
  protected optionVisible(_option: ChoiceOption, _group: ChoiceGroup): boolean {
    return true;
  }

  /**
   * Which groups start open. Default: the first group, plus any with changes.
   * Subclasses can prefer a named group (e.g. Style only).
   */
  protected groupOpen(group: ChoiceGroup, index: number): boolean {
    return index === 0 || this.#visibleOptions(group).some((o) => this._value[o.option] != null);
  }

  /** Override to inject look presets (or similar) above a group's option rows. */
  protected renderGroupBody(_group: ChoiceGroup, options: ChoiceOption[]): TemplateResult {
    return html`${options.map((o) => (o.toggle ? this.#toggle(o) : this.#choice(o)))}`;
  }

  /** Override for a custom collapsed-row summary (e.g. Style look name). */
  protected groupSummary(group: ChoiceGroup, options: ChoiceOption[]): string {
    return this.#defaultSummary(options) || group.help || "All on Default";
  }

  /** Count of changed options shown on the collapsed row badge. */
  protected groupChangedCount(options: ChoiceOption[]): number {
    return options.filter((o) => this._value[o.option] != null).length;
  }

  #visibleOptions(group: ChoiceGroup): ChoiceOption[] {
    return group.options.filter((o) => this.optionVisible(o, group));
  }

  override render() {
    return html`
      <div class="cd-head">
        <p class="cd-help">${this.intro}</p>
        ${Object.keys(this._value).length
          ? html`<button type="button" class="cd-link" @click=${() => { this._value = {}; this.dispatchEvent(new UmbChangeEvent()); }}>Reset all to default</button>`
          : nothing}
      </div>
      ${this.groups.map((group, i) => {
        const options = this.#visibleOptions(group);
        // Style (and similar) groups may still render a look strip when fine-tune rows are hidden.
        const body = this.renderGroupBody(group, options);
        if (options.length === 0 && group.title !== "Style") return nothing;
        const changed = this.groupChangedCount(group.options.filter((o) => this.optionVisible(o, group) || this._value[o.option] != null));
        return html`
        <details class="cd-group" ?open=${this.groupOpen(group, i)}>
          <summary>
            <span class="cd-summary-text">
              <span class="cd-summary-title">${group.title}</span>
              <span class="cd-help">${this.groupSummary(group, options)}</span>
            </span>
            ${changed ? html`<span class="cd-changed">${changed} changed</span>` : nothing}
            <span class="cd-chevron" aria-hidden="true"></span>
          </summary>
          <div class="cd-body">${body}</div>
        </details>`;
      })}
    `;
  }

  /** The chosen values of a group in words, e.g. "Floating · Large corners", shown on its collapsed row. */
  #defaultSummary(options: ChoiceOption[]): string {
    return options
      .filter((o) => this._value[o.option] != null)
      .map((o) => (o.toggle ? o.label : `${o.label}: ${this.catalog[o.option]?.find(([v]) => v === this._value[o.option])?.[1] ?? ""}`))
      .join(" · ");
  }

  #choice({ option, label, help }: ChoiceOption): TemplateResult {
    const value = this._value[option] ?? null;
    const id = `cd-${option}`;
    const fallback = this.defaultLabel(option);
    const fallbackKey = fallback.trim().toLowerCase();
    // Hide catalog tiles that only repeat the Default meaning (e.g. "None" next to "Default · None"),
    // but keep the tile if it is the currently stored value so the selection stays visible.
    const choices = (this.catalog[option] ?? []).filter(
      ([choice, name]) => value === choice || name.trim().toLowerCase() !== fallbackKey,
    );
    const visual = (v: string | null) => this.optionVisual(option, v);
    const pictures = visual(null) !== undefined;
    return html`<div class="cd-field">
      <span class="cd-label" id=${id}>${label}</span>
      ${help ? html`<span class="cd-help">${help}</span>` : nothing}
      <div class="cd-tiles ${pictures ? "cd-tiles--visual" : ""}" role="group" aria-labelledby=${id}>
        <button type="button" class="cd-tile cd-tile--default" aria-pressed=${value == null}
          aria-label=${`Default: ${fallback}`} @click=${() => this.set(option, null)}>
          ${pictures ? html`<span class="cd-visual" aria-hidden="true">${visual(null)}</span>` : nothing}
          Default <span class="cd-help" aria-hidden="true">${fallback}</span>
        </button>
        ${choices.map(([choice, name]) => html`<button type="button" class="cd-tile" aria-pressed=${value === choice}
          @click=${() => this.set(option, choice)}>${pictures ? html`<span class="cd-visual" aria-hidden="true">${visual(choice)}</span>` : nothing}${name}</button>`)}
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

  static override styles: CSSResultGroup = css`
    :host { display: block; font-family: var(--uui-font-family), sans-serif; }
    .cd-head { display: flex; justify-content: space-between; align-items: baseline; gap: 12px; margin-bottom: 12px; }
    .cd-help { display: block; color: var(--uui-color-text-alt); font-size: 12.5px; font-weight: 400; line-height: 1.4; }
    .cd-link { background: none; border: 0; padding: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; font: inherit; white-space: nowrap; }
    .cd-group { border: 1px solid var(--uui-color-border); border-radius: 12px; margin-bottom: 10px; background: var(--uui-color-surface); }
    .cd-group[open] { border-color: var(--uui-color-border-emphasis); }
    summary { cursor: pointer; display: flex; align-items: center; gap: 12px; padding: 12px 16px; list-style: none; border-radius: 12px; }
    summary::-webkit-details-marker { display: none; }
    summary:hover { background: var(--uui-color-surface-alt); }
    .cd-group[open] > summary { border-bottom: 1px solid var(--uui-color-border); border-radius: 12px 12px 0 0; }
    .cd-summary-text { display: grid; gap: 3px; flex: 1; min-width: 0; }
    .cd-summary-title { font-weight: 700; font-size: 13.5px; }
    .cd-summary-text .cd-help { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .cd-changed { font-size: 11px; padding: 3px 9px; border-radius: 6px; background: color-mix(in srgb, var(--uui-color-selected) 12%, transparent); color: var(--uui-color-selected); font-weight: 600; white-space: nowrap; }
    .cd-chevron { width: 8px; height: 8px; border-right: 2px solid currentColor; border-bottom: 2px solid currentColor; transform: rotate(45deg); margin: 0 4px 4px; opacity: .7; flex: none; }
    .cd-group[open] .cd-chevron { transform: rotate(-135deg); margin-bottom: -4px; }
    .cd-body { padding: 4px 16px 12px; }
    .cd-fine { border-top: 1px solid var(--uui-color-border); margin-top: 8px; padding-top: 2px; }
    .cd-field { display: grid; gap: 6px; margin: 14px 0; }
    .cd-label { font-weight: 600; font-size: 13px; }
    .cd-tiles { display: flex; flex-wrap: wrap; gap: 8px; }
    .cd-tile {
      font: inherit; font-size: 13px; padding: 7px 12px; border: 1px solid var(--uui-color-border); border-radius: 8px;
      background: var(--uui-color-surface); color: inherit; cursor: pointer; display: inline-flex; gap: 6px; align-items: baseline;
    }
    .cd-tile[aria-pressed="true"] { background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: var(--uui-color-selected); }
    .cd-tile[aria-pressed="true"] .cd-help { color: inherit; opacity: .85; }
    .cd-tile--default .cd-help { display: inline; font-size: 11px; }
    .cd-tiles--visual { display: grid; grid-template-columns: repeat(auto-fill, minmax(84px, 1fr)); }
    .cd-tiles--visual .cd-tile { flex-direction: column; align-items: center; text-align: center; gap: 4px; padding: 8px 6px; font-size: 12px; }
    .cd-tiles--visual .cd-tile--default .cd-help { display: block; }
    .cd-tiles--visual .cd-tile[aria-pressed="true"] { background: color-mix(in srgb, var(--uui-color-selected) 9%, var(--uui-color-surface)); color: inherit; box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
    .cd-visual { display: block; line-height: 0; }
    .cd-tile:focus-visible, .cd-link:focus-visible, summary:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .cd-check { display: flex; gap: 8px; align-items: flex-start; margin: 14px 0; }
  `;
}
