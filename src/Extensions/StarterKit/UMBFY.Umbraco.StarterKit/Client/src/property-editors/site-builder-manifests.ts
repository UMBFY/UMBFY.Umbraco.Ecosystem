import { PE_ANALYTICS_PROVIDER_PICKER, PE_BREADCRUMB_PLACEMENT_PICKER, PE_BREADCRUMB_STYLE_PICKER, PE_CHOICE, PE_COLUMNS_PICKER, PE_COMPONENT_DESIGNER, PE_DROPDOWN_CHIP_PICKER, PE_FOOTER_DESIGNER, PE_LAYOUT_PREVIEW, PE_PAGE_LAYOUT_PICKER, PE_HEADER_DESIGNER, PE_ICON_PICKER, PE_MENU_DESIGNER, PE_NEWSLETTER_TARGET, PE_THEME_DESIGNER, PE_VARIANT_PICKER, PE_VISUAL_CHOICE } from "../constants.js";

/**
 * Site Builder editors. Unlike the styling editors (Umbraco.Plain.Json), these run on built-in
 * schemas so the stored values stay compatible with Umbraco's own editors. The Theme Designer
 * stores a ThemeRecipe as JSON.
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
  {
    type: "propertyEditorUi",
    alias: PE_THEME_DESIGNER,
    name: "UMBFY Theme Designer",
    elementName: "umbfy-sk-theme-designer",
    element: () => import("./theme-designer.element.js"),
    meta: {
      label: "Theme Designer",
      icon: "icon-brush",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_NEWSLETTER_TARGET,
    name: "UMBFY Newsletter List",
    elementName: "umbfy-sk-newsletter-target",
    element: () => import("./newsletter-target.element.js"),
    meta: {
      label: "Newsletter List",
      icon: "icon-message-unopened",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_HEADER_DESIGNER,
    name: "UMBFY Header Designer",
    elementName: "umbfy-sk-header-designer",
    element: () => import("./header-designer.element.js"),
    meta: {
      label: "Header Designer",
      icon: "icon-navigation-horizontal",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_MENU_DESIGNER,
    name: "UMBFY Menu Designer",
    elementName: "umbfy-sk-menu-designer",
    element: () => import("./menu-designer.element.js"),
    meta: {
      label: "Menu Designer",
      icon: "icon-navigation",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_FOOTER_DESIGNER,
    name: "UMBFY Footer Designer",
    elementName: "umbfy-sk-footer-designer",
    element: () => import("./footer-designer.element.js"),
    meta: {
      label: "Footer Designer",
      icon: "icon-layout",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_COMPONENT_DESIGNER,
    name: "UMBFY Component Designer",
    elementName: "umbfy-sk-component-designer",
    element: () => import("./component-designer.element.js"),
    meta: {
      label: "Component Designer",
      icon: "icon-brush",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_LAYOUT_PREVIEW,
    name: "UMBFY Layout Preview",
    elementName: "umbfy-sk-layout-preview",
    element: () => import("./layout-preview.element.js"),
    meta: {
      label: "Layout Preview",
      icon: "icon-layout",
      group: "Common",
      propertyEditorSchemaAlias: "Umbraco.Plain.Json",
      settings: {
        properties: [{ alias: "kind", label: "Layout", description: "header or footer", propertyEditorUiAlias: "Umb.PropertyEditorUi.TextBox" }],
      },
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_PAGE_LAYOUT_PICKER,
    name: "UMBFY Page Layout Picker",
    elementName: "umbfy-sk-page-layout-picker",
    element: () => import("./page-layout-picker.element.js"),
    meta: {
      label: "Page Layout Picker",
      icon: "icon-layout",
      group: "Layout",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_ANALYTICS_PROVIDER_PICKER,
    name: "UMBFY Analytics Provider Picker",
    elementName: "umbfy-sk-analytics-provider-picker",
    element: () => import("./analytics-provider-picker.element.js"),
    meta: {
      label: "Analytics Provider Picker",
      icon: "icon-chart",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_BREADCRUMB_STYLE_PICKER,
    name: "UMBFY Breadcrumb Style Picker",
    elementName: "umbfy-sk-breadcrumb-style-picker",
    element: () => import("./breadcrumb-style-picker.element.js"),
    meta: {
      label: "Breadcrumb Style Picker",
      icon: "icon-navigation-horizontal",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_BREADCRUMB_PLACEMENT_PICKER,
    name: "UMBFY Breadcrumb Placement Picker",
    elementName: "umbfy-sk-breadcrumb-placement-picker",
    element: () => import("./breadcrumb-placement-picker.element.js"),
    meta: {
      label: "Breadcrumb Placement Picker",
      icon: "icon-navigation-vertical",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_CHOICE,
    name: "UMBFY Choice",
    elementName: "umbfy-sk-choice",
    element: () => import("./choice.element.js"),
    meta: {
      label: "Choice (stored as text)",
      icon: "icon-list",
      group: "Lists",
      propertyEditorSchemaAlias: "Umbraco.Plain.String",
      settings: {
        properties: [
          { alias: "items", label: "Options", description: "One \"value|Label\" per line or comma separated.", propertyEditorUiAlias: "Umb.PropertyEditorUi.TextArea" },
          { alias: "allowCustom", label: "Allow other values", description: "Adds \"Other…\" with a text box.", propertyEditorUiAlias: "Umb.PropertyEditorUi.Toggle" },
        ],
      },
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_DROPDOWN_CHIP_PICKER,
    name: "UMBFY Dropdown Chip Picker",
    elementName: "umbfy-sk-dropdown-chip-picker",
    element: () => import("./dropdown-chip-picker.element.js"),
    meta: {
      label: "Dropdown Chip Picker",
      icon: "icon-checkbox",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_VISUAL_CHOICE,
    name: "UMBFY Visual Choice",
    elementName: "umbfy-sk-visual-choice",
    element: () => import("./visual-choice.element.js"),
    meta: {
      label: "Visual Choice (pictures)",
      icon: "icon-thumbnails-small",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
      settings: {
        properties: [
          {
            alias: "visual",
            label: "Pictures",
            description: "card-type, image-position, aspect-ratio, card-width or card-height. Empty: recognised from the options.",
            propertyEditorUiAlias: "Umb.PropertyEditorUi.TextBox",
          },
        ],
      },
    },
  },
  {
    type: "propertyEditorUi",
    alias: PE_COLUMNS_PICKER,
    name: "UMBFY Columns Picker",
    elementName: "umbfy-sk-columns-picker",
    element: () => import("./columns-picker.element.js"),
    meta: {
      label: "Columns Picker",
      icon: "icon-columns",
      group: "Pickers",
      propertyEditorSchemaAlias: "Umbraco.Integer",
    },
  },
];
