/**
 * `<umbfy-property-rules-property-picker>` — the reusable property selection control.
 *
 * Used wherever a rule names a property: condition sources, rule targets, and the preview.
 * Deliberately not a plain `<select>`: a Document Type with eighty properties across six
 * tabs is unusable as one long dropdown, which is the failure this control exists to avoid.
 *
 * - searchable by name, alias and property editor;
 * - grouped by the content type's own tabs and property groups, in the author's order;
 * - inherited composition properties labelled as such;
 * - a property whose editor supports none of the needed operators is shown but not
 *   selectable, with the reason given in text rather than by colour alone;
 * - single or multiple selection, with a live count.
 *
 * Styling comes from the Umbraco UI Library and Umbraco's own theme tokens. There is no
 * UMBFY design system here and no hardcoded brand colour, so the control follows the host's
 * light and dark themes and any customer restyle.
 */

import { css, customElement, html, nothing, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";

import type { PropertyDefinitionModel } from "../api/wire-types.js";

/** Fired when the selection changes. `detail.selected` holds the property keys. */
export class UmbfyPropertySelectionChangeEvent extends Event {
  static readonly TYPE = "umbfy-property-selection-change";

  constructor(readonly selected: readonly string[]) {
    super(UmbfyPropertySelectionChangeEvent.TYPE, { bubbles: true, composed: true });
  }
}

interface PropertyGroup {
  readonly name: string;
  readonly properties: readonly PropertyDefinitionModel[];
}

const UNGROUPED = "#umbfyPropertyRules_ungrouped";

@customElement("umbfy-property-rules-property-picker")
export class UmbfyPropertyRulesPropertyPickerElement extends UmbLitElement {
  /** The properties to choose from, in the content type's own order. */
  @property({ type: Array })
  properties: readonly PropertyDefinitionModel[] = [];

  /** Currently selected property keys. */
  @property({ type: Array })
  selected: readonly string[] = [];

  /** Allow more than one selection. */
  @property({ type: Boolean, attribute: "multiple" })
  multiple = false;

  /**
   * Only properties whose editor supports every one of these operators are selectable.
   * Empty means every property is selectable. Unsupported properties stay visible, because
   * hiding them would leave an author wondering where a property went.
   */
  @property({ type: Array, attribute: false })
  requiredOperators: readonly string[] = [];

  /** Property keys that cannot be selected, with the reason shown to the author. */
  @property({ type: Object, attribute: false })
  blocked: Readonly<Record<string, string>> = {};

  /** Disables the whole control. */
  @property({ type: Boolean, reflect: true })
  disabled = false;

  @state()
  private _search = "";

  /** Groups matching the current search, preserving the content type's own ordering. */
  private get _groups(): readonly PropertyGroup[] {
    const term = this._search.trim().toLowerCase();

    const matches = this.properties.filter((candidate) => {
      if (term === "") {
        return true;
      }
      return (
        candidate.name.toLowerCase().includes(term)
        || candidate.alias.toLowerCase().includes(term)
        || candidate.editorAlias.toLowerCase().includes(term)
      );
    });

    const byGroup = new Map<string, PropertyDefinitionModel[]>();
    for (const candidate of matches) {
      const key = candidate.groupName ?? UNGROUPED;
      const bucket = byGroup.get(key);
      if (bucket === undefined) {
        byGroup.set(key, [candidate]);
      } else {
        bucket.push(candidate);
      }
    }

    return [...byGroup.entries()].map(([name, properties]) => ({
      name,
      properties: [...properties].sort((left, right) => left.sortOrder - right.sortOrder),
    }));
  }

  /** Why a property cannot be selected, or undefined when it can. */
  #blockedReason(candidate: PropertyDefinitionModel): string | undefined {
    const explicit = this.blocked[candidate.key];
    if (explicit !== undefined) {
      return explicit;
    }

    if (this.requiredOperators.length === 0) {
      return undefined;
    }

    const missing = this.requiredOperators.filter(
      (operator) => !candidate.operators.includes(operator),
    );

    return missing.length === 0
      ? undefined
      : `#umbfyPropertyRules_operatorNotSupportedHere`;
  }

  #onSearch(event: Event): void {
    this._search = (event.target as HTMLInputElement).value ?? "";
  }

  #toggle(candidate: PropertyDefinitionModel): void {
    if (this.disabled || this.#blockedReason(candidate) !== undefined) {
      return;
    }

    const already = this.selected.includes(candidate.key);

    const next = this.multiple
      ? already
        ? this.selected.filter((key) => key !== candidate.key)
        : [...this.selected, candidate.key]
      : already
        ? []
        : [candidate.key];

    this.selected = next;
    this.dispatchEvent(new UmbfyPropertySelectionChangeEvent(next));
  }

  #onKeyDown(event: KeyboardEvent, candidate: PropertyDefinitionModel): void {
    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      this.#toggle(candidate);
    }
  }

  override render() {
    const groups = this._groups;

    return html`
      <div class="toolbar">
        <uui-input
          type="search"
          .value=${this._search}
          ?disabled=${this.disabled}
          label=${this.localize.term("umbfyPropertyRules_searchProperties")}
          placeholder=${this.localize.term("umbfyPropertyRules_searchPropertiesPlaceholder")}
          @input=${this.#onSearch}></uui-input>
        ${this.multiple
          ? html`<span class="count" aria-live="polite">
              ${this.localize.term("umbfyPropertyRules_selectedCount", this.selected.length)}
            </span>`
          : nothing}
      </div>

      ${groups.length === 0
        ? html`<p class="empty">${this.localize.term("umbfyPropertyRules_noPropertiesMatch")}</p>`
        : html`
            <div
              class="groups"
              role=${this.multiple ? "group" : "radiogroup"}
              aria-label=${this.localize.term("umbfyPropertyRules_properties")}>
              ${repeat(
                groups,
                (group) => group.name,
                (group) => this.#renderGroup(group),
              )}
            </div>
          `}
    `;
  }

  #renderGroup(group: PropertyGroup) {
    return html`
      <section class="group">
        <h5 class="group-name">${this.localize.string(group.name)}</h5>
        <ul>
          ${repeat(
            group.properties,
            (candidate) => candidate.key,
            (candidate) => this.#renderProperty(candidate),
          )}
        </ul>
      </section>
    `;
  }

  #renderProperty(candidate: PropertyDefinitionModel) {
    const isSelected = this.selected.includes(candidate.key);
    const blockedReason = this.#blockedReason(candidate);
    const isBlocked = blockedReason !== undefined;

    return html`
      <li>
        <div
          class="row ${isSelected ? "selected" : ""} ${isBlocked ? "blocked" : ""}"
          role=${this.multiple ? "checkbox" : "radio"}
          aria-checked=${isSelected ? "true" : "false"}
          aria-disabled=${isBlocked || this.disabled ? "true" : "false"}
          tabindex=${isBlocked || this.disabled ? "-1" : "0"}
          @click=${() => this.#toggle(candidate)}
          @keydown=${(event: KeyboardEvent) => this.#onKeyDown(event, candidate)}>
          <uui-icon name=${iconForEditor(candidate.editorUiAlias ?? candidate.editorAlias)}></uui-icon>

          <span class="labels">
            <span class="name">${candidate.name}</span>
            <code class="alias">${candidate.alias}</code>
          </span>

          <span class="badges">
            ${candidate.isMandatory
              ? html`<uui-tag look="secondary" title=${this.localize.term("umbfyPropertyRules_mandatoryOnContentType")}>
                  ${this.localize.term("umbfyPropertyRules_mandatory")}
                </uui-tag>`
              : nothing}
            ${candidate.variesByCulture
              ? html`<uui-tag look="secondary" title=${this.localize.term("umbfyPropertyRules_variesByCultureHint")}>
                  ${this.localize.term("umbfyPropertyRules_variesByCulture")}
                </uui-tag>`
              : nothing}
            ${candidate.isInherited
              ? html`<uui-tag look="placeholder" title=${this.localize.term("umbfyPropertyRules_inheritedHint")}>
                  ${this.localize.term("umbfyPropertyRules_inherited")}
                </uui-tag>`
              : nothing}
            ${isSelected
              ? html`<uui-icon
                  name="icon-check"
                  aria-label=${this.localize.term("umbfyPropertyRules_selected")}></uui-icon>`
              : nothing}
          </span>
        </div>

        ${isBlocked
          ? html`<p class="reason">
              <uui-icon name="icon-alert"></uui-icon>
              ${this.localize.string(blockedReason)}
            </p>`
          : nothing}
      </li>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .toolbar {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-3);
      }

      .toolbar uui-input {
        flex: 1;
      }

      .count {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        white-space: nowrap;
      }

      .groups {
        max-height: 24rem;
        overflow-y: auto;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }

      .group + .group {
        border-top: 1px solid var(--uui-color-divider);
      }

      .group-name {
        margin: 0;
        padding: var(--uui-size-space-2) var(--uui-size-space-4);
        background: var(--uui-color-surface-alt);
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        position: sticky;
        top: 0;
      }

      ul {
        list-style: none;
        margin: 0;
        padding: 0;
      }

      .row {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        cursor: pointer;
      }

      .row:hover {
        background: var(--uui-color-surface-emphasis);
      }

      /* Selection is shown by the check icon as well as the background, so it does not
         depend on colour alone. */
      .row.selected {
        background: var(--uui-color-selected);
        color: var(--uui-color-selected-contrast);
      }

      .row:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }

      .row.blocked {
        cursor: not-allowed;
        opacity: 0.6;
      }

      .labels {
        display: flex;
        flex-direction: column;
        min-width: 0;
        flex: 1;
      }

      .name {
        font-weight: 600;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }

      .alias {
        color: inherit;
        opacity: 0.75;
        font-size: var(--uui-type-small-size);
      }

      .badges {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        flex-shrink: 0;
      }

      .reason {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        margin: 0;
        padding: 0 var(--uui-size-space-4) var(--uui-size-space-3)
          calc(var(--uui-size-space-4) + var(--uui-size-space-5));
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .empty {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

/**
 * Maps a property editor to a backoffice icon. The backoffice derives an icon from the
 * editor UI manifest; this mirrors the common cases and falls back to a neutral icon rather
 * than guessing, so a custom editor shows something sensible instead of nothing.
 */
export function iconForEditor(editorAlias: string): string {
  const alias = editorAlias.toLowerCase();

  if (alias.includes("truefalse") || alias.includes("toggle")) return "icon-checkbox";
  if (alias.includes("richtext") || alias.includes("tiny")) return "icon-document-word";
  if (alias.includes("textarea")) return "icon-article";
  if (alias.includes("textbox") || alias.includes("textstring")) return "icon-edit";
  if (alias.includes("mediapicker")) return "icon-picture";
  if (alias.includes("urlpicker") || alias.includes("multiurl")) return "icon-link";
  if (alias.includes("contentpicker") || alias.includes("documentpicker")) return "icon-document";
  if (alias.includes("memberpicker") || alias.includes("userpicker")) return "icon-user";
  if (alias.includes("datepicker") || alias.includes("datetime")) return "icon-calendar";
  if (alias.includes("numeric") || alias.includes("integer") || alias.includes("decimal")) return "icon-calculator";
  if (alias.includes("dropdown") || alias.includes("radiobutton") || alias.includes("checkboxlist")) return "icon-indent";
  if (alias.includes("tags")) return "icon-tags";
  if (alias.includes("colorpicker") || alias.includes("eyedropper")) return "icon-colorpicker";
  if (alias.includes("blockgrid")) return "icon-grid";
  if (alias.includes("blocklist")) return "icon-thumbnail-list";
  if (alias.includes("slider")) return "icon-equalizer";
  if (alias.includes("upload") || alias.includes("file")) return "icon-document-dashed-line";

  return "icon-document-list";
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-property-rules-property-picker": UmbfyPropertyRulesPropertyPickerElement;
  }
}
