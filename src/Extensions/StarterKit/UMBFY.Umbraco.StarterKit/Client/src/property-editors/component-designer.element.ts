import { html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import {
  COMPONENT_CHOICES,
  componentDefault,
  matchStyleLook,
  OVERLAP_OPTIONS,
  STYLE_LOOKS,
  TIMING_OPTIONS,
  type StyleLookId,
} from "../shared/component-design.js";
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
  protected readonly intro = html`Everything starts on <em>Default</em>, which follows the theme. Animations are skipped for visitors who prefer reduced motion.`;
  protected readonly groups: ChoiceGroup[] = [
    {
      title: "Style",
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
        { option: "density", label: "Space inside cards" },
        { option: "columnGap", label: "Space between columns" },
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
    return componentDefault(option);
  }

  protected override groupSummary(group: ChoiceGroup, options: ChoiceOption[]): string {
    if (group.title === "Style") {
      const look = matchStyleLook(this._value);
      if (!this._customiseStyle && look) return STYLE_LOOKS.find((l) => l.id === look)?.name ?? look;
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
    if ((TIMING_OPTIONS as readonly string[]).includes(option.option)) {
      const anim = this._value.animation;
      return anim != null && anim !== "none";
    }
    if ((OVERLAP_OPTIONS as readonly string[]).includes(option.option)) {
      return this._value.overlap != null;
    }
    if (group.title === "Style") {
      const look = matchStyleLook(this._value);
      const showFine = this._customiseStyle || look == null;
      return showFine;
    }
    return true;
  }

  /** Style opens by default; other groups only when they already have changes. */
  protected override groupOpen(group: ChoiceGroup, _index: number): boolean {
    if (group.title === "Style") return true;
    return group.options.some((o) => this.optionVisible(o, group) && this._value[o.option] != null);
  }

  protected override renderGroupBody(group: ChoiceGroup, options: ChoiceOption[]) {
    if (group.title !== "Style") return super.renderGroupBody(group, options);
    const look = matchStyleLook(this._value);
    const active: StyleLookId | "custom" = this._customiseStyle || look == null ? "custom" : look;
    return html`
      <div class="cd-field">
        <span class="cd-label">Look</span>
        <span class="cd-help">One click sets panel, corners and shadow together.</span>
        <div class="cd-tiles" role="group" aria-label="Style look">
          ${STYLE_LOOKS.map(
            (l) => html`<button type="button" class="cd-tile" aria-pressed=${active === l.id}
              title=${l.help} @click=${() => this.#applyLook(l.id)}>${l.name}</button>`,
          )}
          <button type="button" class="cd-tile" aria-pressed=${active === "custom"}
            @click=${() => { this._customiseStyle = true; }}>Customise</button>
        </div>
      </div>
      ${options.length
        ? html`<div class="cd-fine">${super.renderGroupBody(group, options)}</div>`
        : html`<p class="cd-help">Pick <em>Customise</em> to fine-tune panel, border, corners and shadow.</p>`}
    `;
  }

  #applyLook(id: StyleLookId): void {
    const look = STYLE_LOOKS.find((l) => l.id === id);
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
}

export default UmbfySkComponentDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-component-designer": UmbfySkComponentDesignerElement;
  }
}
