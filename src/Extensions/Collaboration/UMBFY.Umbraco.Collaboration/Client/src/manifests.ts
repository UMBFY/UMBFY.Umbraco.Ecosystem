export const HEADER_APP_ALIAS = "UMBFY.Collaboration.HeaderApp";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "headerApp",
    alias: HEADER_APP_ALIAS,
    name: "Collaboration",
    element: () => import("./components/collaboration-header-app.element.js"),
    weight: 50,
  },
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.ResourceWorkspaceContext.Document",
    name: "UMBFY Collaboration Document Resource Presence",
    api: () => import("./services/collaboration-resource-context.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "document",
      },
    ],
  },
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.ResourceWorkspaceContext.Media",
    name: "UMBFY Collaboration Media Resource Presence",
    api: () => import("./services/collaboration-resource-context.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "media",
      },
    ],
  },
];
