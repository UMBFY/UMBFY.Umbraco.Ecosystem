export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "dashboard",
    alias: "UMBFY.ContentGuard.Dashboard",
    name: "Content Guard Dashboard",
    element: () => import("./components/content-guard-dashboard.element.js"),
    weight: 10,
    meta: {
      label: "Content Guard",
      pathname: "content-guard",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Content",
      },
    ],
  },
];
