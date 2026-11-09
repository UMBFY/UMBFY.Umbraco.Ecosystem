import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { MENU_CHOICES, menuDefault } from "../shared/menu-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup } from "./choice-designer.base.js";

/**
 * Menu Design (SK-08.4.4): the look of dropdowns and mega menus. On a Menu node it overrides the
 * website's Menu Design; on Website Settings it is the default for every menu, automatic ones too.
 */
@customElement("umbfy-sk-menu-designer")
export class UmbfySkMenuDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = MENU_CHOICES;
  protected readonly intro = html`Dropdowns and mega menus follow the website's theme. Pick a <strong>Style</strong>, then fine-tune it; <em>Default</em> keeps the theme's look.`;
  protected readonly groups: ChoiceGroup[] = [
    { title: "Style", options: [{ option: "preset", label: "Style", help: "A starting point; every option below can still be changed." }] },
    {
      title: "Size & spacing",
      options: [
        { option: "width", label: "Dropdown width" },
        { option: "padding", label: "Padding" },
        { option: "itemGap", label: "Space between entries" },
        { option: "iconSpacing", label: "Space next to icons" },
      ],
    },
    {
      title: "Look",
      options: [
        { option: "background", label: "Background", help: "Brand colour and Dark turn the text light." },
        { option: "border", label: "Border" },
        { option: "radius", label: "Corners" },
        { option: "shadow", label: "Shadow" },
      ],
    },
    {
      title: "Interaction",
      options: [
        { option: "hover", label: "Hovered entry" },
        { option: "active", label: "Current page" },
        { option: "animation", label: "Opening", help: "Visitors who prefer reduced motion always get none." },
      ],
    },
  ];

  protected defaultLabel(option: string): string {
    return menuDefault(this._value.preset as string | undefined, option);
  }
}

export default UmbfySkMenuDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-menu-designer": UmbfySkMenuDesignerElement;
  }
}
