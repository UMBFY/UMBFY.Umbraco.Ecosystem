import { PE_ICON_PICKER, PE_VARIANT_PICKER } from "../constants.js";

/**
 * Site Builder editors. Unlike the styling editors (Umbraco.Plain.Json), these run on built-in
 * schemas so the stored values stay compatible with Umbraco's own editors.
 */
export const siteBuilderManifests: Array<UmbExtensionManifest> = [
  {
    type: "propertyEditorUi",
    alias: PE_VARIANT_PICKER,
    name: "UMBFY Variant Picker",
    elementName: "umbfy-sk-variant-picker",
    element: () => import("./variant-picker.element.js"),
    meta: {
      label: "Component Style Picker",
      icon: "icon-thumbnails-small",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_ICON_PICKER,
    name: "UMBFY Icon Picker",
    elementName: "umbfy-sk-icon-picker",
    element: () => import("./icon-picker.element.js"),
    meta: {
      label: "Icon Picker",
      icon: "icon-favorite",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.Plain.String",
    },
  },
];
