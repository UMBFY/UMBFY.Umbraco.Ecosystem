import {
  INQIVO_SECTION_ALIAS,
  INQIVO_OVERVIEW_PATH,
  INQIVO_FORMS_PATH,
  INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS,
  INQIVO_WORKFLOW_ACTION_MODAL_ALIAS,
  INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS,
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
      items: [
        { label: "Overview", icon: "icon-home", path: INQIVO_OVERVIEW_PATH },
        { label: "Forms", icon: "icon-document", path: INQIVO_FORMS_PATH, childrenElement: "umbfy-inqivo-form-navigation" },
      ],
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
  {
    type: "sectionView",
    alias: "umbfyInqivo.SectionView.Forms",
    name: "Inqivo Forms",
    element: () => import("./ui/inqivo-forms.element.js"),
    weight: 90,
    meta: { label: "Forms", pathname: "forms", icon: "icon-document" },
    conditions: [{ alias: "Umb.Condition.SectionAlias", match: INQIVO_SECTION_ALIAS }],
  },
  {
    type: "modal",
    alias: INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS,
    name: "Inqivo submission details sidebar",
    element: () => import("./ui/inqivo-submission-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: INQIVO_WORKFLOW_ACTION_MODAL_ALIAS,
    name: "Inqivo workflow action sidebar",
    element: () => import("./ui/inqivo-workflow-action.modal.element.js"),
  },
  {
    type: "modal",
    alias: INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS,
    name: "Inqivo workflow execution sidebar",
    element: () => import("./ui/inqivo-workflow-execution.modal.element.js"),
  },
];
