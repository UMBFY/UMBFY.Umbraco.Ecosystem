export const DASHBOARD_GETTING_STARTED = "Umbfy.StarterKit.Dashboard.GettingStarted";
export const DASHBOARD_STARTER_SITES = "Umbfy.StarterKit.Dashboard.StarterSites";
export const DASHBOARD_COMPONENT_PLAYGROUND = "Umbfy.StarterKit.Dashboard.ComponentPlayground";
export const WORKSPACE_DESIGNS_GALLERY = "Umbfy.StarterKit.WorkspaceView.DesignsGallery";
export const WORKSPACE_INSTAGRAM = "Umbfy.StarterKit.WorkspaceView.Instagram";

export const dashboardManifests: Array<UmbExtensionManifest> = [
  {
    // SK v1 (#267): the tab right after Starter Sites (weight 50), so the Content section still opens on the same
    // dashboard as before; Getting Started is never forced on existing sites.
    type: "dashboard",
    alias: DASHBOARD_GETTING_STARTED,
    name: "UMBFY Getting Started",
    element: () => import("./getting-started.element.js"),
    weight: 49,
    meta: {
      label: "Getting Started",
      pathname: "getting-started",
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
