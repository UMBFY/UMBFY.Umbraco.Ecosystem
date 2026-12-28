import { css, html, customElement, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UmbDocumentTypeDetailRepository } from "@umbraco-cms/backoffice/document-type";
import { UmbDataTypeDetailRepository } from "@umbraco-cms/backoffice/data-type";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import type { UmbPropertyTypeModel } from "@umbraco-cms/backoffice/content-type";
import type { DesignPalette } from "../api/design.api.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import { THEME_COLOUR_FIELDS } from "../shared/theme-swatches.js";
import {
  HEADING_GROUPS,
  addNamedStyle,
  byRole,
  isEmpty,
  namedStyles,
  readBlockList,
  readLibraryConfig,
  removeNamedStyle,
  scalar,
  sectionLook,
  sectionLookVars,
  updateNamedStyle,
  type BlockListValue,
  type NamedStyle,
  type StyleLibraryConfig,
  type StyleLibraryRole,
  typeLook,
  typeLookStyle,
} from "../shared/style-library.js";
import { UMBFY_STYLE_MODAL, type StyleModalGroup } from "../modals/style-modal.token.js";
import { buttonLook } from "../shared/style-library.js";
import { buttonPreviewStyles, previewButton } from "../shared/button-preview.js";

/** The words a library uses, by kind. */
const WORDS: Record<string, { noun: string; list: string; baseCaption: string; addHint: string; hint: string }> = {
  sections: {
    noun: "section style",
    list: "Section styles",
    baseCaption: "The starting point for every section",
    addHint: "A different look, such as a dark band or a call to action.",
    hint: "Blocks pick one of these in Settings › Section style. A style changes only what it sets; everything else follows the Base section.",
  },
  buttons: {
    noun: "button style",
    list: "Button styles",
    baseCaption: "The starting point for every button",
    addHint: "Another look, such as an outline or a gradient call to action.",
    hint: "Buttons pick one of these by name. A style changes only what it sets; everything else follows the Base button. Hover a card to see it on hover.",
  },
  headings: {
    noun: "heading style",
    list: "Heading styles",
    baseCaption: "Scale, weight and case of every heading",
    addHint: "",
    hint: "Open a level to give it its own font, colour, weight, spacing and sizes. A level changes only what it sets; everything else follows the Base heading. A band with its own colours keeps its own heading colour.",
  },
};

/**
 * UMBFY Style Library (0.105): a theme tab's styles as cards (the base style first, then the named ones, then
 * "New style"). Opening a card edits the style in a sidebar with a live preview. The library owns no value: the
 * base style is the theme's own fields and the named styles the tab's Block List collection, both in Advanced,
 * written here through the property dataset so the theme's Save and Discard work as for any other field.
 */
@customElement("umbfy-sk-style-library")
export class UmbfySkStyleLibraryElement extends UmbLitElement {
  /** Unused: the library stores nothing of its own. */
  @property() public value = "";

  @property({ type: Boolean, reflect: true }) public readonly = false;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._config = readLibraryConfig(config?.getValueByAlias("library"));
    void this.#watch();
    void this.#loadTypes();
  }

  @state() private _config?: StyleLibraryConfig;
  @state() private _base: Record<string, unknown> = {};
  @state() private _collection: BlockListValue = readBlockList(undefined);
  @state() private _palette?: DesignPalette;
  @state() private _baseSize = 16;
  @state() private _error?: string;

  #dataset?: typeof UMB_PROPERTY_DATASET_CONTEXT.TYPE;
  #contentTypeUnique?: string;
  #colours: Record<string, unknown> = {};
  #baseTypes = new Map<string, UmbPropertyTypeModel>();
  #namedTypes = new Map<string, UmbPropertyTypeModel>();
  #editorAliases: Record<string, string> = {};
  #types?: Promise<void>;

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, (dataset) => {
      this.#dataset = dataset ?? undefined;
      void this.#watch();
    });
    this.consumeContext(UMB_CONTENT_WORKSPACE_CONTEXT, (workspace) => {
      const unique = (workspace as unknown as { getContentTypeUnique?: () => string | undefined } | undefined)?.getContentTypeUnique?.();
      if (unique) this.#contentTypeUnique = unique;
      void this.#loadTypes();
    });
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  /** Follows the base fields, the collection and the theme's colours on the open draft. */
  async #watch(): Promise<void> {
    const dataset = this.#dataset;
    const config = this._config;
    if (!dataset || !config) return;
    for (const field of config.fields) {
      if (!field.baseAlias) continue;
      const alias = field.baseAlias;
      this.observe(await dataset.propertyValueByAlias(alias), (value) => (this._base = { ...this._base, [alias]: value }), `umbfy-lib-${alias}`);
    }

    this.observe(
      await dataset.propertyValueByAlias(config.collectionAlias),
      (value) => (this._collection = readBlockList(value)),
      "umbfy-lib-collection",
    );
    if (config.roles?.length) {
      this.observe(
        await dataset.propertyValueByAlias("typeBaseSize"),
        (value) => (this._baseSize = Number(scalar(value)) || 16),
        "umbfy-lib-base-size",
      );
    }

    for (const alias of [...THEME_COLOUR_FIELDS.map(([a]) => a), "colorPalette"]) {
      this.observe(await dataset.propertyValueByAlias(alias), (value) => (this.#colours[alias] = value), `umbfy-lib-colour-${alias}`);
    }
  }

  /** The property types (and editors) of the base fields and of the named style element, fetched once. */
  #loadTypes(): Promise<void> {
    const config = this._config;
    if (!config || !this.#contentTypeUnique) return Promise.resolve();
    this.#types ??= (async () => {
      try {
        const repository = new UmbDocumentTypeDetailRepository(this);
        const [owner, element] = await Promise.all([
          repository.requestByUnique(this.#contentTypeUnique!),
          repository.requestByUnique(config.elementTypeKey),
        ]);
        for (const p of owner.data?.properties ?? []) this.#baseTypes.set(p.alias, p);
        for (const p of element.data?.properties ?? []) this.#namedTypes.set(p.alias, p);

        const dataTypes = new UmbDataTypeDetailRepository(this);
        await Promise.all(
          [...this.#namedTypes.values()].map(async (p) => {
            const { data } = await dataTypes.requestByUnique(p.dataType.unique);
            if (data?.editorAlias) this.#editorAliases[p.alias] = data.editorAlias;
          }),
        );
      } catch {
        this._error = "The style settings could not be loaded. Reload the page to try again.";
        this.#types = undefined;
      }
    })();
    return this.#types;
  }

  #groups(which: "base" | "named"): StyleModalGroup[] {
    const config = this._config!;
    const types = which === "base" ? this.#baseTypes : this.#namedTypes;
    return config.groups.map((group) => ({
      alias: group.alias,
      title: group.title,
      properties: config.fields
        .filter((f) => f.group === group.alias)
        .map((f) => (which === "base" ? f.baseAlias : f.namedAlias))
        .map((alias) => (alias ? types.get(alias) : undefined))
        .filter((p): p is UmbPropertyTypeModel => !!p),
    }));
  }

  #roles(which: "base" | "named"): Record<string, string> {
    const roles: Record<string, string> = {};
    for (const f of this._config!.fields) {
      const alias = which === "base" ? f.baseAlias : f.namedAlias;
      if (alias) roles[alias] = f.role;
    }

    return roles;
  }

  async #open(style: NamedStyle | "base" | "new", role?: StyleLibraryRole): Promise<void> {
    const config = this._config;
    if (!config) return;
    await this.#loadTypes();
    const manager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    if (!manager) return;

    const isBase = style === "base";
    const isNew = style === "new";
    const which = isBase ? "base" : "named";
    const values: Record<string, unknown> = isBase
      ? Object.fromEntries(config.fields.filter((f) => f.baseAlias).map((f) => [f.baseAlias!, this._base[f.baseAlias!]]))
      : isNew
        ? {}
        : { ...style.values };
    const count = namedStyles(this._collection, config.nameAlias).length;

    const modal = manager.open(this, UMBFY_STYLE_MODAL, {
      data: {
        kind: config.kind,
        headline: role ? role.label : isBase ? config.baseName : isNew ? `New ${this.#words.noun}` : style.name,
        name: role
          ? role.id
          : isBase
            ? undefined
            : isNew
              ? `${this.#words.noun[0].toUpperCase()}${this.#words.noun.slice(1)} ${count + 1}`
              : style.name,
        role,
        baseSize: this._baseSize,
        roleList: config.roles,
        description: config.baseDescription,
        isBase,
        isNew,
        groups: this.#groups(which),
        values,
        roles: this.#roles(which),
        inherited: byRole(config, this._base, "base"),
        context: { ...this.#colours },
        palette: this._palette,
        readonly: this.readonly,
      },
    });
    const result = await modal.onSubmit().catch(() => undefined);
    if (!result || this.readonly || !this.#dataset) return;

    if (isBase) {
      for (const field of config.fields) {
        if (field.baseAlias) this.#dataset.setPropertyValue(field.baseAlias, result.values[field.baseAlias] ?? null);
      }
      return;
    }

    let next = this._collection;
    if (result.action === "delete" && !isNew) {
      next = removeNamedStyle(next, style.key);
    } else if (result.action === "delete" || (role && isNew && Object.values(result.values).every(isEmpty))) {
      // Nothing set on a role that had no row: there is nothing to add.
      return;
    } else if (result.action === "duplicate" && !isNew && !role) {
      next = addNamedStyle(next, config.elementTypeKey, `${result.name} (copy)`, config.nameAlias, result.values, this.#editorAliases).value;
    } else if (isNew) {
      next = addNamedStyle(next, config.elementTypeKey, result.name, config.nameAlias, result.values, this.#editorAliases).value;
    } else {
      next = updateNamedStyle(next, style.key, result.name, config.nameAlias, result.values, this.#editorAliases);
    }

    this.#dataset.setPropertyValue(config.collectionAlias, next);
  }

  get #words() {
    return WORDS[this._config?.kind ?? ""] ?? WORDS.sections;
  }

  override render() {
    if (this._error) return html`<uui-box><p class="error">${this._error}</p></uui-box>`;
    const config = this._config;
    if (!config) return html`<p class="error">This style library is not configured.</p>`;
    const base = byRole(config, this._base, "base");
    const styles = namedStyles(this._collection, config.nameAlias);
    if (config.roles?.length) return this.#roleCards(config, config.roles, styles, base);
    return html`
      <div class="grid" role="list" aria-label=${this.#words.list}>
        ${this.#card(config.baseName, this.#words.baseCaption, base, {}, () => this.#open("base"), true)}
        ${styles.map((style) =>
          this.#card(style.name, this.#summary(style), byRole(config, style.values, "named"), base, () => this.#open(style)),
        )}
        <button type="button" class="card add" ?disabled=${this.readonly} @click=${() => this.#open("new")}>
          <uui-icon name="icon-add"></uui-icon>
          <strong>New ${this.#words.noun}</strong>
          <small>${this.#words.addHint}</small>
        </button>
      </div>
      <p class="hint">${this.#words.hint}</p>
    `;
  }

  /** A library of fixed styles (Headings): the base, then a card per role, grouped; a role without a row follows the base. */
  #roleCards(config: StyleLibraryConfig, roles: StyleLibraryRole[], styles: NamedStyle[], base: Record<string, unknown>) {
    const groups = [...new Set(roles.map((r) => r.group))];
    const page = this._palette?.schemes.find((s) => s.id === "page")?.background ?? "#ffffff";
    const card = (role: StyleLibraryRole) => {
      const style = styles.find((s) => s.name === role.id);
      const own = style ? byRole(config, style.values, "named") : {};
      const look = typeLook(role.id, own, base, this._baseSize, this._palette, role.group);
      return html`<button
        type="button"
        role="listitem"
        class="card"
        title=${`Open ${role.label}`}
        @click=${() => this.#open(style ?? "new", role)}
      >
        <span class="type-tile" style=${`background:${page}`}>
          <span style=${typeLookStyle(look, Math.min(look.sizes.desktop, 34))}>${role.label}</span>
        </span>
        <strong>${role.label}</strong>
        <small>${style ? this.#summary(style) : "Follows the base"} · ${look.sizes.mobile}–${look.sizes.desktop}px</small>
      </button>`;
    };
    const baseRows = roles.filter((r) => HEADING_GROUPS.includes(r.group)).slice(2, 5);
    return html`
      <div class="grid" role="list" aria-label=${this.#words.list}>
        <button type="button" role="listitem" class="card" title=${`Open ${config.baseName}`} @click=${() => this.#open("base")}>
          <span class="type-tile ladder" style=${`background:${page}`}>
            ${baseRows.map((r) => {
              const look = typeLook(r.id, {}, base, this._baseSize, this._palette, r.group);
              return html`<span style=${typeLookStyle(look, Math.min(look.sizes.desktop, 26))}>${r.label}</span>`;
            })}
          </span>
          <strong>${config.baseName} <span class="badge">Base</span></strong>
          <small>${this.#words.baseCaption}</small>
        </button>
      </div>
      ${groups.map(
        (group) => html`<h4 class="role-group">${group}</h4>
          <div class="grid" role="list" aria-label=${group}>${roles.filter((r) => r.group === group).map(card)}</div>`,
      )}
      <p class="hint">${this.#words.hint}</p>
    `;
  }

  #summary(style: NamedStyle): string {
    const set = Object.values(style.values).filter((v) => !isEmpty(v)).length;
    return set === 0 ? "Same as the base" : `${set} setting${set === 1 ? "" : "s"} of its own`;
  }

  #card(name: string, caption: string, own: Record<string, unknown>, base: Record<string, unknown>, onOpen: () => void, isBase = false) {
    if (this._config?.kind === "buttons") {
      const look = buttonLook(own, isBase ? {} : base, this._palette);
      const page = this._palette?.schemes.find((s) => s.id === "page")?.background ?? "#ffffff";
      return html`<button type="button" role="listitem" class="card" title=${`Open ${name}`} @click=${onOpen}>
        <span class="btn-tile" style=${`background:${page}`}>
          ${previewButton(look, "Button", "rest")} ${previewButton(look, "Hover", "hover")}
        </span>
        <strong>${name}${isBase ? html` <span class="badge">Base</span>` : nothing}</strong>
        <small>${caption}</small>
      </button>`;
    }

    const look = sectionLook(own, isBase ? {} : base, this._palette);
    return html`<button type="button" role="listitem" class="card" title=${`Open ${name}`} @click=${onOpen}>
      <span class="tile" style=${sectionLookVars(look)}>
        <span class="t-eyebrow">Eyebrow</span>
        <span class="t-heading">Heading</span>
        <span class="t-text">Text with <u>a link</u></span>
        <span class="t-btn">Button</span>
      </span>
      <strong>${name}${isBase ? html` <span class="badge">Base</span>` : nothing}</strong>
      <small>${caption}</small>
    </button>`;
  }

  static override styles = [
    buttonPreviewStyles,
    css`
      .type-tile {
        display: flex;
        align-items: center;
        min-height: 104px;
        padding: 12px 16px;
        border: 1px solid var(--uui-color-divider);
        border-radius: 6px;
        overflow: hidden;
      }
      .type-tile > span {
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
      .type-tile.ladder {
        flex-direction: column;
        align-items: flex-start;
        justify-content: center;
        gap: 4px;
      }
      .role-group {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-3);
        font-size: 13px;
        color: var(--uui-color-text-alt);
        text-transform: uppercase;
        letter-spacing: 0.04em;
      }
      .btn-tile {
        display: flex;
        flex-wrap: wrap;
        gap: 10px;
        align-items: center;
        justify-content: center;
        min-height: 104px;
        padding: 12px;
        border: 1px solid var(--uui-color-divider);
        border-radius: 6px;
      }
      .btn-tile .b {
        font-size: 12px;
      }
      :host {
        display: block;
      }
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
        gap: var(--uui-size-space-4);
      }
      .card {
        display: grid;
        gap: 6px;
        align-content: start;
        text-align: left;
        padding: 10px;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        font: inherit;
        color: inherit;
        cursor: pointer;
      }
      .card:hover,
      .card:focus-visible {
        border-color: var(--uui-color-interactive-emphasis);
        box-shadow: var(--uui-shadow-depth-1);
      }
      .card small {
        color: var(--uui-color-text-alt);
        font-size: 12px;
      }
      .tile {
        display: grid;
        gap: 3px;
        justify-items: start;
        padding: 14px;
        min-height: 104px;
        background: var(--bg);
        color: var(--text);
        border: var(--border-width) solid var(--border-color);
        border-radius: var(--radius);
        box-shadow: var(--shadow);
        text-align: var(--align);
      }
      .tile > span {
        justify-self: stretch;
      }
      .t-eyebrow {
        color: var(--eyebrow);
        font-size: 9px;
        font-weight: 700;
        letter-spacing: 0.1em;
        text-transform: uppercase;
      }
      .t-heading {
        color: var(--heading);
        font-weight: 700;
        font-size: 15px;
      }
      .t-text {
        font-size: 11px;
      }
      .t-text u {
        color: var(--link);
      }
      .t-btn {
        justify-self: var(--align) !important;
        width: max-content;
        margin-top: 4px;
        padding: 3px 10px;
        border-radius: 6px;
        background: var(--btn-bg);
        color: var(--btn-text);
        border: 1px solid var(--btn-border);
        font-size: 10px;
        font-weight: 600;
      }
      .badge {
        margin-left: 4px;
        padding: 1px 6px;
        border-radius: 999px;
        background: var(--uui-color-divider);
        font-size: 10px;
        font-weight: 600;
        vertical-align: middle;
      }
      .card.add {
        place-items: center;
        place-content: center;
        text-align: center;
        min-height: 170px;
        border-style: dashed;
      }
      .card.add uui-icon {
        font-size: 20px;
      }
      .card[disabled] {
        cursor: not-allowed;
        opacity: 0.6;
      }
      .hint {
        margin: var(--uui-size-space-4) 0 0;
        color: var(--uui-color-text-alt);
        font-size: 12px;
      }
      .error {
        color: var(--uui-color-danger);
      }
    `,
  ];
}

export default UmbfySkStyleLibraryElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-style-library": UmbfySkStyleLibraryElement;
  }
}
