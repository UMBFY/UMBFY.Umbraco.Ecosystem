import {
  INQIVO_SECTION_ALIAS,
  INQIVO_OVERVIEW_PATH,
} from "./constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "section",
    alias: INQIVO_SECTION_ALIAS,
    name: "Inqivo",
    weight: 35,
    element: () => import("./ui/inqivo-section.element.js"),
    meta: { label: "Inqivo", pathname: "inqivo" },
  },
  {
    type: "umbfyPackageNavigation",
    alias: "umbfyInqivo.Navigation",
    name: "Inqivo Navigation",
    weight: 100,
    meta: {
      label: "Inqivo",
      section: INQIVO_SECTION_ALIAS,
      items: [{ label: "Overview", icon: "icon-home", path: INQIVO_OVERVIEW_PATH }],
    },
  } as unknown as UmbExtensionManifest,
  {
    type: "sectionView",
    alias: "umbfyInqivo.SectionView.Overview",
    name: "Inqivo Overview",
    element: () => import("./ui/inqivo-overview.element.js"),
    weight: 100,
    meta: { label: "Overview", pathname: "overview", icon: "icon-home" },
    conditions: [{ alias: "Umb.Condition.SectionAlias", match: INQIVO_SECTION_ALIAS }],
  },
];
