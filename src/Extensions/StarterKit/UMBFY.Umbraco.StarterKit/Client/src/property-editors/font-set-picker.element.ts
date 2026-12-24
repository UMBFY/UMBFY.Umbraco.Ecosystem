import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { fetchThemeFonts, type ThemeDesignerFont } from "../api/theme-designer.api.js";
import { loadFontSpecimens } from "../shared/visual-controls.js";

/** A ready heading + body pairing. A set with one font uses it for everything. */
export interface FontSet {
  id: string;
  name: string;
  note: string;
  heading: string;
  body: string;
}

/** The fields a set fills, on the same Fonts tab. */
export const HEADING_FIELD = "fontHeadingId";
export const BODY_FIELD = "fontBodyId";

/**
 * Ready pairings, each tried on a real page: a heading face and a body face that read well together. Every id is a
 * font of the package's own catalogue (a server test checks it), so a set never names a font the site cannot load.
 */
export const FONT_SETS: readonly FontSet[] = [
  { id: "clean", name: "Clean", note: "Inter for everything", heading: "google:inter", body: "google:inter" },
  { id: "modern", name: "Modern", note: "Space Grotesk · Inter", heading: "google:space-grotesk", body: "google:inter" },
  { id: "editorial", name: "Editorial", note: "Fraunces · DM Sans", heading: "google:fraunces", body: "google:dm-sans" },
  { id: "classic", name: "Classic", note: "Playfair Display · Source Sans 3", heading: "google:playfair-display", body: "google:source-sans-3" },
  { id: "friendly", name: "Friendly", note: "Poppins · Open Sans", heading: "google:poppins", body: "google:open-sans" },
  { id: "corporate", name: "Corporate", note: "IBM Plex Sans for everything", heading: "google:ibm-plex-sans", body: "google:ibm-plex-sans" },
  { id: "elegant", name: "Elegant", note: "Cormorant Garamond · Lato", heading: "google:cormorant-garamond", body: "google:lato" },
  { id: "bold", name: "Bold", note: "Syne · DM Sans", heading: "google:syne", body: "google:dm-sans" },
  { id: "geometric", name: "Geometric", note: "Outfit · Figtree", heading: "google:outfit", body: "google:figtree" },
  { id: "bookish", name: "Bookish", note: "Lora for everything", heading: "google:lora", body: "google:lora" },
  { id: "system", name: "Fastest", note: "System fonts · downloads nothing", heading: "system:sans", body: "system:sans" },
  { id: "system-serif", name: "Fast serif", note: "System serif · system sans", heading: "system:serif", body: "system:sans" },
];

/** The set whose two fonts the fields hold now, if any. */
export function matchingSet(heading: string, body: string): FontSet | undefined {
  return FONT_SETS.find((s) => s.heading === heading && s.body === body);
}

const FALLBACK = "system-ui, sans-serif";

/**
 * UMBFY Font Set (0.105): the Fonts tab's first choice, as the Colours tab's palettes are. Picking a set fills the
 * Heading font and Body font fields on the open draft through the property dataset, so those two fields stay the
 * one owner of each value (Save and Publish save them, Discard undoes them) and either can still be changed on its
 * own afterwards. This property only keeps the id of the set last applied, and says when the fonts have since been
 * changed by hand.
 */
@customElement("umbfy-sk-font-set-picker")
export class UmbfySkFontSetPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = typeof raw === "string" ? raw.trim() : "";
  }

  public get value(): string | undefined {
    return this._value.length ? this._value : undefined;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value = "";
  @state() private _heading = "";
  @state() private _body = "";
  @state() private _fonts: ThemeDesignerFont[] = [];

  #dataset?: typeof UMB_PROPERTY_DATASET_CONTEXT.TYPE;

  constructor() {
    super();
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      void fetchThemeFonts(async () => auth.getOpenApiConfiguration())
        .then((fonts) => (this._fonts = fonts))
        .catch(() => (this._fonts = []));
    });
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, async (dataset) => {
      this.#dataset = dataset;
      if (!dataset) return;
      this.observe(await dataset.propertyValueByAlias<string>(HEADING_FIELD), (v) => (this._heading = typeof v === "string" ? v : ""), "_heading");
      this.observe(await dataset.propertyValueByAlias<string>(BODY_FIELD), (v) => (this._body = typeof v === "string" ? v : ""), "_body");
    });
  }

  #apply(set: FontSet): void {
    if (this.readonly) return;
    this.#dataset?.setPropertyValue(HEADING_FIELD, set.heading);
    this.#dataset?.setPropertyValue(BODY_FIELD, set.body);
    this._value = set.id;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #stack(id: string): string {
    return this._fonts.find((f) => f.id === id)?.stack ?? FALLBACK;
  }

  override render() {
    const names = FONT_SETS.flatMap((s) => [s.heading, s.body])
      .map((id) => this._fonts.find((f) => f.id === id))
      .filter((f): f is ThemeDesignerFont => !!f && f.source === "google")
      .map((f) => f.name);
    loadFontSpecimens([...new Set(names)], "Heading looks like this Body text reads well");
    const current = matchingSet(this._heading, this._body);
    const chosen = FONT_SETS.find((s) => s.id === this._value);
    const changed = chosen && current?.id !== chosen.id;

    return html`<div class="sets" role="radiogroup" aria-label="Font sets">
        ${FONT_SETS.map((set) => {
          const on = current?.id === set.id;
          return html`<button
            type="button"
            role="radio"
            class="set"
            aria-checked=${on ? "true" : "false"}
            ?disabled=${this.readonly}
            @click=${() => this.#apply(set)}
          >
            <span class="h" style=${`font-family:${this.#stack(set.heading)}`}>Heading looks like this</span>
            <span class="b" style=${`font-family:${this.#stack(set.body)}`}>Body text reads well</span>
            <span class="meta"><strong>${set.name}</strong> · ${set.note}</span>
          </button>`;
        })}
      </div>
      ${changed
        ? html`<p class="note" role="status">
            The fonts were changed after <strong>${chosen!.name}</strong> was applied; the Heading font and Body
            font fields below hold what the site uses.
          </p>`
        : nothing}
      ${!current && !chosen
        ? html`<p class="note" role="status">
            Your fonts are set one by one below. Pick a set to fill both at once; either can still be changed
            on its own afterwards.
          </p>`
        : nothing}`;
  }

  static override styles = css`
    :host { display: block; }
    .sets { display: grid; grid-template-columns: repeat(auto-fill, minmax(210px, 1fr)); gap: 10px; }
    .set {
      display: grid; gap: 4px; justify-items: start; padding: 12px 14px; text-align: left; cursor: pointer; font: inherit;
      border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); color: var(--uui-color-text);
    }
    .set:hover:not([disabled]) { border-color: var(--uui-color-border-emphasis); }
    .set[aria-checked="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
    .set:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .h { font-size: 19px; font-weight: 700; line-height: 1.2; }
    .b { font-size: 14px; line-height: 1.4; color: var(--uui-color-text-alt); }
    .meta { margin-top: 4px; font-size: 11px; color: var(--uui-color-text-alt); }
    .meta strong { color: var(--uui-color-text); }
    .note {
      margin: 10px 0 0; padding: 6px 8px; font-size: 12px; line-height: 1.4; border-radius: 4px;
      border-left: 3px solid var(--uui-color-border-emphasis, #c4c4c4); background: var(--uui-color-surface-alt);
    }
  `;
}

export default UmbfySkFontSetPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-font-set-picker": UmbfySkFontSetPickerElement;
  }
}
