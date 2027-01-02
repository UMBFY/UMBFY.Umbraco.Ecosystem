import { css, html, customElement, property, state, unsafeCSS, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import {
  COMPONENT_CHOICES,
  componentDefault,
  itemDefault,
  ITEM_LOOKS,
  matchStyleLook,
  optionApplies,
  OVERLAP_OPTIONS,
  STYLE_LOOKS,
  TIMING_OPTIONS,
  type StyleLook,
  type StyleLookId,
} from "../shared/component-design.js";
import { UMB_BLOCK_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/block";
import { designVisual, designVisualStyles } from "../shared/design-visuals.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup, type ChoiceOption } from "./choice-designer.base.js";

/**
 * Design & Motion (SK-08.4.6) on a section or marketing component: a panel look, spacing, an entrance
 * animation and hover effects. Background, padding, width and visibility stay on the Appearance tab.
 *
 * Progressive disclosure: Style opens by default with look presets; timing appears only with an entrance
 * animation; overlap extras only with a position; Hover / Parallax / Position stay under Effects.
 */
@customElement("umbfy-sk-component-designer")
export class UmbfySkComponentDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = COMPONENT_CHOICES;
  /**
   * 0.76: a data type with `scope: "item"` edits one card or item (Card, Feature, Statistic, Testimonial or Plan
   * settings): only what one item can use — its look, corners (shape), shadow, border, inner space and hover — with
   * every choice drawn. Values are the same Component Design JSON, so nothing stored changes.
   */
  @state() private _scope: "section" | "item" = "section";

  /** Element type of the block's content: a choice that does nothing on that component is not offered. */
  @state() private _contentTypeKey?: string;

  constructor() {
    super();
    this.consumeContext(UMB_BLOCK_WORKSPACE_CONTEXT, (block) => {
      if (block) this.observe(block.content.contentTypeId, (id) => (this._contentTypeKey = id ?? undefined), "umbfyBlockContentType");
    });
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._scope = config?.getValueByAlias<string>("scope") === "item" ? "item" : "section";
  }

  protected get intro(): TemplateResult {
    return this._scope === "item"
      ? html`Shape and depth of this item only. <em>Default</em> keeps the grid's card look from the theme.`
      : html`Everything starts on <em>Default</em>, which follows the theme. Animations are skipped for visitors who prefer reduced motion.`;
  }

  protected get groups(): ChoiceGroup[] {
    return this._scope === "item" ? UmbfySkComponentDesignerElement.itemGroups : UmbfySkComponentDesignerElement.sectionGroups;
  }

  static readonly itemGroups: ChoiceGroup[] = [
    {
      title: "Shape & depth",
      help: "Look, corners, shadow and border of this item.",
      options: [
        { option: "radius", label: "Corners", help: "The item's shape." },
        { option: "shadow", label: "Shadow" },
        { option: "border", label: "Border" },
        { option: "preset", label: "Panel" },
      ],
    },
    {
      title: "Space inside",
      help: "Room between the edge and the content.",
      options: [{ option: "density", label: "Padding" }],
    },
    {
      title: "Hover",
      help: "When a visitor points at it or tabs to it.",
      options: [{ option: "hover", label: "On hover", help: "Skipped for visitors who prefer reduced motion." }],
    },
  ];

  static readonly sectionGroups: ChoiceGroup[] = [
    {
      title: "Panel & border",
      help: "Turn the content into a card or panel.",
      options: [
        { option: "preset", label: "Panel" },
        { option: "border", label: "Border" },
        { option: "radius", label: "Corners" },
        { option: "shadow", label: "Shadow" },
      ],
    },
    {
      title: "Spacing",
      help: "Space around and inside this block.",
      options: [
        { option: "margin", label: "Space above and below" },
        { option: "density", label: "Space inside", help: "Inside cards, rows and steps, or between the heading, text and buttons." },
        { option: "columnGap", label: "Space between columns", help: "Between cards and items, or between the copy and its picture." },
      ],
    },
    {
      title: "Animation",
      help: "How the component appears.",
      options: [
        { option: "animation", label: "Entrance", help: "\"Items one by one\" reveals cards, plans or logos in turn." },
        { option: "duration", label: "Speed" },
        { option: "delay", label: "Delay" },
        { option: "easing", label: "Feel" },
        { option: "trigger", label: "Starts" },
      ],
    },
    {
      title: "Effects",
      help: "Hover, parallax and overlap — optional extras.",
      options: [
        { option: "hover", label: "Cards and items on hover", help: "Also shown when an item has keyboard focus." },
        { option: "parallax", label: "Parallax", help: "Moves images and backgrounds slightly as the page scrolls. Skipped when the visitor prefers reduced motion." },
        { option: "overlap", label: "Position", help: "The content rises into the next-door section while this block's background stays in place, so pair it with a panel style (Card, Elevated, Inverted…) above." },
        { option: "overlapSize", label: "Overlap amount" },
        { option: "overlapMobile", label: "On phones" },
      ],
    },
  ];

  /** When true, show the four Style fine-tune rows (also auto when values don't match a look). */
  @state() private _customiseStyle = false;

  protected defaultLabel(option: string): string {
    return this._scope === "item" ? itemDefault(option) : componentDefault(option);
  }

  protected override optionVisual(option: string, value: string | null): TemplateResult | undefined {
    return designVisual(option, value);
  }

  get #looks(): readonly StyleLook[] {
    return this._scope === "item" ? ITEM_LOOKS : STYLE_LOOKS;
  }

  protected override groupSummary(group: ChoiceGroup, options: ChoiceOption[]): string {
    if (group.title === "Style") {
      const look = matchStyleLook(this._value, this.#looks);
      if (!this._customiseStyle && look) return this.#looks.find((l) => l.id === look)?.name ?? look;
      const fine = ["preset", "border", "radius", "shadow"]
        .filter((k) => this._value[k] != null)
        .map((k) => this.catalog[k]?.find(([v]) => v === this._value[k])?.[1] ?? k)
        .join(" · ");
      return fine || (options.length ? super.groupSummary(group, options) : "Custom");
    }
    return super.groupSummary(group, options);
  }

  protected override groupChangedCount(options: ChoiceOption[]): number {
    if (options.length) return super.groupChangedCount(options);
    // Style look applied with fine-tune rows hidden — still count underlying style keys.
    return ["preset", "border", "radius", "shadow"].filter((k) => this._value[k] != null).length;
  }

  protected override optionVisible(option: ChoiceOption, group: ChoiceGroup): boolean {
    if (this._scope === "section" && !optionApplies(option.option, this._contentTypeKey, this._value[option.option])) return false;
    if ((TIMING_OPTIONS as readonly string[]).includes(option.option)) {
      const anim = this._value.animation;
      return anim != null && anim !== "none";
    }
    if ((OVERLAP_OPTIONS as readonly string[]).includes(option.option)) {
      return this._value.overlap != null;
    }
    if (group.title === "Style") {
      // One item: corners and shadow are the point, so they are always shown under the looks.
      if (this._scope === "item") return true;
      const look = matchStyleLook(this._value);
      const showFine = this._customiseStyle || look == null;
      return showFine;
    }
    return true;
  }

  /** Style opens by default; other groups only when they already have changes. */
  protected override groupOpen(group: ChoiceGroup, _index: number): boolean {
    if (group.title === "Style") return true;
    if (this._scope === "item") return group.options.some((o) => this._value[o.option] != null) || group.title === "Space inside";
    return group.options.some((o) => this.optionVisible(o, group) && this._value[o.option] != null);
  }

  protected override renderGroupBody(group: ChoiceGroup, options: ChoiceOption[]) {
    if (group.title !== "Style") return super.renderGroupBody(group, options);
    const looks = this.#looks;
    const look = matchStyleLook(this._value, looks);
    const item = this._scope === "item";
    const active: StyleLookId | "custom" = (!item && this._customiseStyle) || look == null ? "custom" : look;
    return html`
      <div class="cd-field">
        <span class="cd-label">Look</span>
        <span class="cd-help">One click sets panel, corners and shadow together${item ? "; fine-tune them below." : "."}</span>
        <div class="cd-tiles cd-tiles--visual" role="group" aria-label="Style look">
          ${looks.map(
            (l) => html`<button type="button" class="cd-tile" aria-pressed=${active === l.id}
              title=${l.help} @click=${() => this.#applyLook(l.id)}>
              <span class="cd-visual" aria-hidden="true">${designVisual("preset", l.values.preset)}</span>${l.name}
              <span class="cd-help">${l.help}</span></button>`,
          )}
          ${item
            ? html``
            : html`<button type="button" class="cd-tile" aria-pressed=${active === "custom"}
                @click=${() => { this._customiseStyle = true; }}><span class="cd-visual" aria-hidden="true">${designVisual("radius", "large")}</span>Customise</button>`}
        </div>
      </div>
      ${options.length
        ? html`<div class="cd-fine">${super.renderGroupBody(group, options)}</div>`
        : html`<p class="cd-help">Pick <em>Customise</em> to fine-tune panel, border, corners and shadow.</p>`}
    `;
  }

  #applyLook(id: StyleLookId): void {
    const look = this.#looks.find((l) => l.id === id);
    if (!look) return;
    this._customiseStyle = false;
    for (const [option, value] of Object.entries(look.values)) {
      super.set(option, value);
    }
  }

  /** Timing choices are dropped (and hidden) without an entrance animation. */
  protected override set(option: string, value: string | boolean | null): void {
    if (["preset", "border", "radius", "shadow"].includes(option)) this._customiseStyle = true;
    super.set(option, value);
    if (option === "animation" && (value == null || value === "none")) {
      for (const timing of TIMING_OPTIONS) if (this._value[timing] != null) super.set(timing, null);
    }
    if (option === "overlap" && value == null) {
      for (const extra of OVERLAP_OPTIONS) if (this._value[extra] != null) super.set(extra, null);
    }
  }

  static override styles = [UmbfyChoiceDesignerElement.styles, css`${unsafeCSS(designVisualStyles)}`];
}

export default UmbfySkComponentDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-component-designer": UmbfySkComponentDesignerElement;
  }
}
