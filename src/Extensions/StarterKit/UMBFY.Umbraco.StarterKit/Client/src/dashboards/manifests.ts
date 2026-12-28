export const DASHBOARD_GETTING_STARTED = "Umbfy.StarterKit.Dashboard.GettingStarted";
export const DASHBOARD_STARTER_SITES = "Umbfy.StarterKit.Dashboard.StarterSites";
export const NAVIGATION = "Umbfy.StarterKit.Navigation";
export const DASHBOARD_FORM_SUBMISSIONS = "Umbfy.StarterKit.Dashboard.FormSubmissions";
export const DASHBOARD_LICENCE = "Umbfy.StarterKit.Dashboard.Licence";
export const DASHBOARD_INSTALLATION = "Umbfy.StarterKit.Dashboard.Installation";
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
  // The Hub reads this and shows these pages as "Starter Kit" in the UMBFY section (docs/architecture/adr/0005); it is
  // data only. Someone without an UMBFY item in the top bar finds them as tabs: the messages in Content, the
  // administrators' pages in Settings. Creating websites is work on content and stays there.
  {
    type: "umbfyPackageNavigation",
    alias: NAVIGATION,
    name: "Starter Kit Navigation",
    weight: 80,
    meta: {
      label: "Starter Kit",
      section: "Umb.Section.Content",
      pathname: "starter-kit",
      items: [
        { label: "Form submissions", icon: "icon-message", path: "form-submissions", dashboard: DASHBOARD_FORM_SUBMISSIONS },
        { label: "Licence", icon: "icon-certificate", path: "licence", dashboard: DASHBOARD_LICENCE, requiresSection: "Umb.Section.Settings" },
        { label: "Installation", icon: "icon-server-alt", path: "installation", dashboard: DASHBOARD_INSTALLATION, requiresSection: "Umb.Section.Settings" },
      ],
    },
  } as unknown as UmbExtensionManifest,
  {
    type: "dashboard",
    alias: DASHBOARD_FORM_SUBMISSIONS,
    name: "UMBFY Form Submissions",
    element: () => import("./form-submissions.element.js"),
    weight: 20,
    meta: {
      label: "Form submissions",
      pathname: "form-submissions",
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
    alias: DASHBOARD_LICENCE,
    name: "UMBFY Starter Kit Licence",
    element: () => import("./licence-page.element.js"),
    weight: 19,
    meta: {
      label: "Starter Kit Licence",
      pathname: "starter-kit-licence",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Settings",
      },
    ],
  },
  {
    type: "dashboard",
    alias: DASHBOARD_INSTALLATION,
    name: "UMBFY Starter Kit Installation",
    element: () => import("./installation-page.element.js"),
    weight: 18,
    meta: {
      label: "Starter Kit Installation",
      pathname: "starter-kit-installation",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Settings",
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
