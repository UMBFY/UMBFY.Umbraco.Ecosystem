import { css, html, customElement, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { UmbPropertyValueData } from "@umbraco-cms/backoffice/property";
import { HEADING_GROUPS, buttonLook, isEmpty, sectionLook, sectionLookVars, typeLook } from "../shared/style-library.js";
import { headingLadder, typePreviewStyles, typeSpecimen } from "../shared/type-preview.js";
import { buttonPreviewStyles, buttonSpecimen } from "../shared/button-preview.js";
import type { StyleModalAction, StyleModalData, StyleModalValue } from "./style-modal.token.js";

const MAX_NAME = 60;

/**
 * UMBFY Style sidebar (0.105): one style of a theme's style library, opened from its card. A live preview sits on
 * top and follows every change; below it the style's fields are grouped the way an editor works through them,
 * each on the same property editor it has in Advanced. Nothing changes on the theme until "Save", and the theme
 * is still saved with its own Save.
 */
@customElement("umbfy-sk-style-modal")
export class UmbfySkStyleModalElement extends UmbModalBaseElement<StyleModalData, StyleModalValue> {
  @state() private _name = "";
  @state() private _values: Record<string, unknown> = {};
  @state() private _open = new Set<string>();
  #ready = false;

  protected override willUpdate(): void {
    if (this.#ready || !this.data) return;
    this.#ready = true;
    this._name = this.data.name ?? "";
    this._values = { ...this.data.values };
    this._open = new Set(this.data.groups.filter((g) => g.properties.length > 0).slice(0, 2).map((g) => g.alias));
  }

  /** The values the property dataset shows: the theme's colours (for the swatches) under the style's own. */
  get #datasetValue(): UmbPropertyValueData[] {
    const all = { ...(this.data?.context ?? {}), ...this._values };
    return Object.entries(all).map(([alias, value]) => ({ alias, value }));
  }

  #onChange(e: Event): void {
    const dataset = e.target as HTMLElement & { value: UmbPropertyValueData[] };
    const fields = new Set(this.data?.groups.flatMap((g) => g.properties.map((p) => p.alias)) ?? []);
    const next: Record<string, unknown> = {};
    for (const entry of dataset.value ?? []) {
      if (fields.has(entry.alias)) next[entry.alias] = entry.value;
    }

    this._values = next;
  }

  #finish(action: StyleModalAction): void {
    this.value = { action, name: this._name.trim().slice(0, MAX_NAME) || "Untitled style", values: { ...this._values } };
    this._submitModal();
  }

  #toggle(alias: string, open: boolean): void {
    const next = new Set(this._open);
    if (open) next.add(alias);
    else next.delete(alias);
    this._open = next;
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;
    return html`<umb-body-layout headline=${data.headline}>
      <div class="layout">
        <div class="preview-pane">${this.#preview()}</div>
        <div class="fields">
          ${data.isBase || data.role
            ? html`<p class="lead">
                ${data.role
                  ? `${data.role.label}: every setting is optional, and an empty one follows the ${HEADING_GROUPS.includes(data.role.group) ? "Base heading" : "theme's text settings"}.`
                  : (data.description ?? "")}
              </p>`
            : html`<uui-box headline="Name">
                <uui-input
                  label="Style name"
                  .value=${this._name}
                  maxlength=${MAX_NAME}
                  ?readonly=${data.readonly}
                  @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
                ></uui-input>
                <p class="help">
                  ${data.kind === "buttons"
                    ? "Shown wherever a button picks its style. Empty settings follow the Base button."
                    : "Shown in the block's Section style picker. Empty settings follow the Base section."}
                </p>
              </uui-box>`}
          <umb-property-dataset .value=${this.#datasetValue} @change=${this.#onChange}>
            ${data.groups.map((group) => this.#group(group.alias, group.title, group.properties))}
          </umb-property-dataset>
        </div>
      </div>
      ${this.#actions()}
    </umb-body-layout>`;
  }

  #group(alias: string, title: string, properties: StyleModalData["groups"][number]["properties"]) {
    if (properties.length === 0) return nothing;
    const set = properties.filter((p) => !isEmpty(this._values[p.alias])).length;
    return html`<details
      class="group"
      ?open=${this._open.has(alias)}
      @toggle=${(e: Event) => this.#toggle(alias, (e.target as HTMLDetailsElement).open)}
    >
      <summary>
        <span>${title}</span>
        <small>${set ? `${set} of ${properties.length} set` : this.data?.isBase ? "Theme defaults" : "Follows the base"}</small>
      </summary>
      <div class="group-body">
        ${properties.map(
          (property) => html`<umb-property-type-based-property
            .property=${property}
            ?readonly=${!!this.data?.readonly}
          ></umb-property-type-based-property>`,
        )}
      </div>
    </details>`;
  }

  #preview() {
    const data = this.data!;
    const own: Record<string, unknown> = {};
    for (const [alias, value] of Object.entries(this._values)) {
      const role = data.roles[alias];
      if (role) own[role] = value;
    }

    const inherited = data.isBase ? {} : data.inherited;
    if (data.kind === "headings") {
      const page = data.palette?.schemes.find((s) => s.id === "page")?.background ?? "#ffffff";
      const caption = html`<div class="caption">Live preview${data.role ? ` · ${data.role.label}` : ""}</div>`;
      if (data.role) {
        const look = typeLook(data.role.id, own, inherited, data.baseSize ?? 16, data.palette, data.role.group);
        return html`<div class="preview-wrap">${caption}${typeSpecimen(look, data.role.id, data.role.label, page)}</div>`;
      }

      const rows = (data.roleList ?? [])
        .filter((r) => HEADING_GROUPS.includes(r.group))
        .map((r) => ({ role: r.id, label: r.label, look: typeLook(r.id, {}, own, data.baseSize ?? 16, data.palette, r.group) }));
      return html`<div class="preview-wrap">${caption}${headingLadder(rows, page)}</div>`;
    }

    if (data.kind === "buttons") {
      const page = data.palette?.schemes.find((s) => s.id === "page")?.background ?? "#ffffff";
      const dark = data.palette?.schemes.find((s) => s.id === "dark")?.background ?? "#0f172a";
      return html`<div class="preview-wrap">
        <div class="caption">Live preview${data.isBase ? "" : ` · ${this._name || "Untitled style"}`}</div>
        ${buttonSpecimen(buttonLook(own, inherited, data.palette), page, dark)}
      </div>`;
    }

    const look = sectionLook(own, inherited, data.palette);
    const eyebrow = html`<span class="eyebrow line-${look.eyebrowLine}">Eyebrow text</span>`;
    return html`<div class="preview-wrap">
      <div class="caption">Live preview${data.isBase ? "" : ` · ${this._name || "Untitled style"}`}</div>
      <section class="band" style=${sectionLookVars(look)}>
        ${look.eyebrowBelow ? nothing : eyebrow}
        <h3>Section heading</h3>
        ${look.eyebrowBelow ? eyebrow : nothing}
        <p class="lead-text">A short description that introduces the section.</p>
        <p>
          Body text with <a href="#" @click=${(e: Event) => e.preventDefault()}>a link (hover it)</a> and
          <mark>highlighted words</mark>.
        </p>
        <ul>
          <li>A list item</li>
          <li>Another list item</li>
        </ul>
        <p class="muted">Muted text, for captions and small print.</p>
        <div class="buttons">
          <span class="btn" role="presentation">Primary action</span>
          <a href="#" class="text-link" @click=${(e: Event) => e.preventDefault()}>Learn more →</a>
        </div>
      </section>
    </div>`;
  }

  #actions() {
    const data = this.data!;
    const close = html`<uui-button slot="actions" look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>`;
    if (data.readonly) return close;
    return html`${data.isBase || data.isNew
        ? nothing
        : data.role
          ? html`<uui-button slot="actions" look="secondary" color="danger" label="Reset to base" @click=${() => this.#finish("delete")}></uui-button>`
          : html`<uui-button slot="actions" look="secondary" color="danger" label="Delete style" @click=${() => this.#finish("delete")}></uui-button>
              <uui-button slot="actions" look="secondary" label="Duplicate" @click=${() => this.#finish("duplicate")}></uui-button>`}
      ${close}
      <uui-button slot="actions" look="primary" color="positive" label=${data.isNew && !data.role ? "Add style" : "Save"} @click=${() => this.#finish("save")}></uui-button>`;
  }

  static override styles = [
    buttonPreviewStyles,
    typePreviewStyles,
    css`
      .layout {
        display: grid;
        gap: var(--uui-size-space-5);
      }
      .preview-pane {
        position: sticky;
        top: calc(var(--uui-size-layout-1) * -1);
        z-index: 2;
        padding-bottom: var(--uui-size-space-3);
        background: var(--uui-color-background);
      }
      .fields {
        display: grid;
        gap: var(--uui-size-space-4);
      }
      .lead,
      .help {
        margin: 0;
        color: var(--uui-color-text-alt);
        font-size: 13px;
      }
      .help {
        margin-top: 6px;
        font-size: 12px;
      }
      uui-input {
        width: 100%;
      }
      .group {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        margin-bottom: var(--uui-size-space-3);
      }
      .group summary {
        display: flex;
        justify-content: space-between;
        align-items: center;
        padding: 12px 16px;
        cursor: pointer;
        font-weight: 700;
      }
      .group summary small {
        font-weight: 400;
        color: var(--uui-color-text-alt);
      }
      .group-body {
        padding: 0 16px 8px;
        border-top: 1px solid var(--uui-color-divider);
      }
      .caption {
        font-size: 12px;
        color: var(--uui-color-text-alt);
        margin-bottom: 6px;
      }
      .band {
        display: grid;
        gap: var(--gap);
        justify-items: start;
        text-align: var(--align);
        padding: var(--pad) 28px;
        background: var(--bg);
        color: var(--text);
        border: var(--border-width) solid var(--border-color);
        border-radius: var(--radius);
        box-shadow: var(--shadow);
        transition: all 0.15s ease;
      }
      .band > * {
        margin: 0;
        justify-self: stretch;
      }
      .band h3 {
        color: var(--heading);
        font-size: 22px;
        line-height: 1.2;
      }
      .eyebrow {
        color: var(--eyebrow);
        font-size: 11px;
        font-weight: 700;
        letter-spacing: 0.1em;
        text-transform: uppercase;
      }
      .eyebrow.line-above {
        border-top: 2px solid var(--eyebrow);
        padding-top: 6px;
      }
      .eyebrow.line-below {
        border-bottom: 2px solid var(--eyebrow);
        padding-bottom: 6px;
      }
      .lead-text {
        font-size: 15px;
      }
      .band p,
      .band li {
        font-size: 13px;
      }
      .band a {
        color: var(--link);
        text-decoration: underline;
      }
      .band a:hover,
      .band a:focus-visible {
        color: var(--link-hover);
      }
      .band mark {
        background: var(--highlight);
        color: var(--highlight-text);
        padding: 0 3px;
        border-radius: 3px;
      }
      .band ul {
        padding-left: 18px;
        list-style-position: inside;
      }
      .band li::marker {
        color: var(--marker);
      }
      .band .muted {
        color: var(--muted);
        font-size: 12px;
      }
      .buttons {
        display: flex;
        gap: 14px;
        align-items: center;
        justify-content: var(--align);
        flex-wrap: wrap;
      }
      .btn {
        display: inline-block;
        padding: 8px 16px;
        border-radius: 8px;
        background: var(--btn-bg);
        color: var(--btn-text);
        border: 2px solid var(--btn-border);
        font-size: 13px;
        font-weight: 600;
        transition: all 0.15s ease;
      }
      .btn:hover {
        background: var(--btn-hover-bg);
        color: var(--btn-hover-text);
      }
      .band .text-link {
        font-size: 13px;
        font-weight: 600;
        text-decoration: none;
      }
    `,
  ];
}

export default UmbfySkStyleModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-style-modal": UmbfySkStyleModalElement;
  }
}
