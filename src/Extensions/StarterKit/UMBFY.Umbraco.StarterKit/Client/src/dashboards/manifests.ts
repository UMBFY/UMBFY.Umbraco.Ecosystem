export const DASHBOARD_STARTER_SITES = "Umbfy.StarterKit.Dashboard.StarterSites";
export const DASHBOARD_COMPONENT_PLAYGROUND = "Umbfy.StarterKit.Dashboard.ComponentPlayground";
export const WORKSPACE_DESIGNS_GALLERY = "Umbfy.StarterKit.WorkspaceView.DesignsGallery";
export const WORKSPACE_INSTAGRAM = "Umbfy.StarterKit.WorkspaceView.Instagram";

export const dashboardManifests: Array<UmbExtensionManifest> = [
  {
    type: "dashboard",
    alias: DASHBOARD_STARTER_SITES,
    name: "UMBFY Starter Sites",
    element: () => import("./starter-sites-dashboard.element.js"),
    weight: 50,
    meta: {
      label: "Starter Sites",
      pathname: "starter-sites",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Content",
      },
    ],
  },
  {
    type: "dashboard",
    alias: DASHBOARD_COMPONENT_PLAYGROUND,
    name: "UMBFY Component Playground",
    element: () => import("./component-playground.element.js"),
    weight: 45,
    meta: {
      label: "Component Playground",
      pathname: "component-playground",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Content",
      },
    ],
  },
  {
    type: "workspaceView",
    alias: WORKSPACE_DESIGNS_GALLERY,
    name: "UMBFY Designs Gallery",
    element: () => import("./designs-gallery.element.js"),
    weight: 200,
    meta: {
      label: "Themes",
      pathname: "themes",
      icon: "icon-brush",
    },
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceContentTypeAlias",
        match: "umbfyDesignsFolder",
      },
    ],
  },
  {
    type: "workspaceView",
    alias: WORKSPACE_INSTAGRAM,
    name: "UMBFY Instagram",
    element: () => import("./instagram-integration.element.js"),
    weight: 80,
    meta: {
      label: "Instagram",
      pathname: "instagram",
      icon: "icon-picture",
    },
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceContentTypeAlias",
        match: "umbfySiteConfig",
      },
    ],
  },
];
