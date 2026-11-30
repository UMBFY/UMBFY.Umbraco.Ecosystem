import {
  CONTENT_SECTION_ALIAS,
  CONTENT_STUDIO_DASHBOARD_ALIAS,
  CONTENT_STUDIO_LOCALIZATION_ALIAS,
} from "./constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: CONTENT_STUDIO_LOCALIZATION_ALIAS,
    name: "English (Content Studio)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  {
    type: "dashboard",
    alias: CONTENT_STUDIO_DASHBOARD_ALIAS,
    name: "Content Studio Dashboard",
    element: () => import("./components/content-studio-dashboard.element.js"),
    weight: 5,
    meta: {
      label: "#contentStudio_dashboardLabel",
      pathname: "content-studio",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: CONTENT_SECTION_ALIAS,
      },
    ],
  },
];
