import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { COMPONENT_CHOICES, componentDefault, OVERLAP_OPTIONS, TIMING_OPTIONS } from "../shared/component-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup } from "./choice-designer.base.js";

/**
 * Design & Motion (SK-08.4.6) on a section or marketing component: a panel look, spacing, an entrance
 * animation and hover effects. Background, padding, width and visibility stay on the Appearance tab.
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
      title: "Hover",
      options: [{ option: "hover", label: "Cards and items on hover", help: "Also shown when an item has keyboard focus." }],
    },
    {
      title: "Depth",
      help: "Scroll-linked movement on media and background images. Skipped when the visitor prefers reduced motion.",
      options: [{ option: "parallax", label: "Parallax", help: "Moves images and backgrounds slightly as the page scrolls." }],
    },
    {
      title: "Position",
      help: "Let this block overlap its neighbour or float as a raised panel. Reading and keyboard order never change.",
      options: [
        { option: "overlap", label: "Position", help: "The content rises into the next-door section while this block's background stays in place, so pair it with a panel style (Card, Elevated, Inverted…) above." },
        { option: "overlapSize", label: "Overlap amount" },
        { option: "overlapMobile", label: "On phones" },
      ],
    },
  ];

  protected defaultLabel(option: string): string {
    return componentDefault(option);
  }

  /** Timing choices are dropped (and hidden by the server) without an entrance animation. */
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
