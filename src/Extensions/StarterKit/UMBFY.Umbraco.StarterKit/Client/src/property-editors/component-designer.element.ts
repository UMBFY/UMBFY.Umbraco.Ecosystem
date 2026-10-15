import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { COMPONENT_CHOICES, componentDefault, OVERLAP_OPTIONS, TIMING_OPTIONS } from "../shared/component-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup, type ChoiceOption } from "./choice-designer.base.js";

/**
 * Design & Motion (SK-08.4.6) on a section or marketing component: a panel look, spacing, an entrance
 * animation and hover effects. Background, padding, width and visibility stay on the Appearance tab.
 *
 * Progressive disclosure: Style opens by default; timing appears only with an entrance animation;
 * overlap amount / phone behaviour appear only with a position; Hover / Depth / Position stay collapsed
 * until changed so the editor does not feel crowded.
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

  protected defaultLabel(option: string): string {
    return componentDefault(option);
  }

  protected override optionVisible(option: ChoiceOption, _group: ChoiceGroup): boolean {
    if ((TIMING_OPTIONS as readonly string[]).includes(option.option)) {
      const anim = this._value.animation;
      return anim != null && anim !== "none";
    }
    if ((OVERLAP_OPTIONS as readonly string[]).includes(option.option)) {
      return this._value.overlap != null;
    }
    return true;
  }

  /** Style opens by default; other groups only when they already have changes. */
  protected override groupOpen(group: ChoiceGroup, _index: number): boolean {
    if (group.title === "Style") return true;
    return group.options.some((o) => this.optionVisible(o, group) && this._value[o.option] != null);
  }

  /** Timing choices are dropped (and hidden) without an entrance animation. */
  protected override set(option: string, value: string | boolean | null): void {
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
