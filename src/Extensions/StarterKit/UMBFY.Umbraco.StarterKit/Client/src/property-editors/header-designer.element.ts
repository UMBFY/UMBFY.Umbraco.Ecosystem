import { html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { HEADER_CHOICES, presetDefault, type HeaderDesign } from "../shared/header-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup } from "./choice-designer.base.js";
import "./layout-builder-panel.element.js";

/**
 * Header Design (SK-08.4.3): fine-tunes the chosen Header Style with fixed, validated choices. Every
 * option starts on "Default", which keeps the style exactly as designed.
 */
@customElement("umbfy-sk-header-designer")
export class UmbfySkHeaderDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = HEADER_CHOICES;
  protected readonly intro = html`Choices refine the <strong>Header Style</strong>. <em>Default</em> keeps the style as designed.`;
  protected readonly groups: ChoiceGroup[] = [
    {
      title: "Layout",
      options: [
        { option: "logoPosition", label: "Logo", help: "Centre splits the menu around the logo." },
        { option: "menuAlign", label: "Menu" },
        { option: "ctaPosition", label: "Buttons" },
        { option: "width", label: "Width" },
      ],
    },
    {
      title: "Size & spacing",
      options: [
        { option: "height", label: "Height" },
        { option: "paddingX", label: "Side padding" },
        { option: "paddingY", label: "Top & bottom padding" },
        { option: "menuGap", label: "Space between menu items" },
      ],
    },
    {
      title: "Look",
      options: [
        { option: "background", label: "Background", help: "Transparent applies over an opening Hero; elsewhere the header stays solid. Brand colour and Dark suit a light (white) logo." },
        { option: "borderPosition", label: "Border" },
        { option: "borderWidth", label: "Border width" },
        { option: "radius", label: "Corners", help: "Most visible on the Floating style." },
        { option: "shadow", label: "Shadow" },
        { option: "offset", label: "Distance from the top", help: "Floating style only." },
      ],
    },
    {
      title: "Scrolling",
      help: "Applies to sticky headers.",
      options: [
        { option: "scrollBackground", label: "After scrolling" },
        { option: "hideOnScroll", label: "Hide while scrolling down", help: "It comes back as soon as the visitor scrolls up.", toggle: true },
      ],
    },
    { title: "Phones", options: [{ option: "mobileLayout", label: "Menu on phones" }] },
  ];

  @state() private _variant?: string;

  constructor() {
    super();
    // Show what "Default" means for the Header Style picked on the same node.
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, async (dataset) => {
      if (!dataset) return;
      this.observe(await dataset.propertyValueByAlias<unknown>("headerVariant"), (v) => {
        const id = Array.isArray(v) ? v[0] : v;
        this._variant = typeof id === "string" && id ? id : "standard";
      });
    });
  }

  protected defaultLabel(option: string): string {
    return presetDefault(this._variant, option as keyof HeaderDesign);
  }

  override render() {
    // SK-08.7: turn this header into a Custom Header Layout (rows of blocks) built from the current style.
    return html`${super.render()}<umbfy-sk-layout-builder-panel kind="header"></umbfy-sk-layout-builder-panel>`;
  }
}

export default UmbfySkHeaderDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-header-designer": UmbfySkHeaderDesignerElement;
  }
}
