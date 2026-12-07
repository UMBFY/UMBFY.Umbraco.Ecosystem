import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { FOOTER_CHOICES, footerDefault } from "../shared/footer-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup } from "./choice-designer.base.js";
import "./layout-builder-panel.element.js";

/**
 * Footer Design (SK-08.4.5): fine-tunes the chosen Footer Style on Website Settings › Footer or a
 * Footer node. Like the Header Design, a Footer node's design replaces the website's.
 */
@customElement("umbfy-sk-footer-designer")
export class UmbfySkFooterDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = FOOTER_CHOICES;
  protected readonly intro = html`The <strong>Footer Style</strong> sets the layout; fine-tune it here. <em>Default</em> keeps the style as designed.`;
  protected readonly groups: ChoiceGroup[] = [
    {
      title: "Columns & spacing",
      options: [
        { option: "columns", label: "Link columns per row", help: "On desktop. Automatic fits as many as there is room for." },
        { option: "columnGap", label: "Space between columns" },
        { option: "width", label: "Width" },
        { option: "spacing", label: "Space above and below" },
      ],
    },
    {
      title: "Look",
      options: [
        { option: "background", label: "Background", help: "Light and Soft grey show your logo in its own colours." },
        { option: "text", label: "Link contrast" },
        { option: "divider", label: "Line above the copyright" },
        { option: "border", label: "Top edge" },
        { option: "shape", label: "Shape" },
        { option: "headings", label: "Column titles" },
        {
          option: "logo",
          label: "Logo on dark backgrounds",
          help: "Automatic shows the Logo for Dark Backgrounds (Site Settings › Company) if there is one, otherwise the logo in white.",
        },
      ],
    },
    {
      title: "Call to action & social",
      options: [
        { option: "cta", label: "Call to action", help: "How the Call to Action Heading, Text and Buttons appear." },
        { option: "social", label: "Social links" },
      ],
    },
    {
      title: "Phones",
      options: [{ option: "stacking", label: "Link columns on phones" }],
    },
  ];

  protected defaultLabel(option: string): string {
    return footerDefault(option);
  }

  override render() {
    // SK-08.6: turn this footer into a Custom Footer Layout (rows of blocks) built from the current style.
    return html`${super.render()}<umbfy-sk-layout-builder-panel kind="footer"></umbfy-sk-layout-builder-panel>`;
  }
}

export default UmbfySkFooterDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-footer-designer": UmbfySkFooterDesignerElement;
  }
}
