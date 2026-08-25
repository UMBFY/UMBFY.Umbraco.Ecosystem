export const HEADER_APP_ALIAS = "UMBFY.Collaboration.HeaderApp";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "headerApp",
    alias: HEADER_APP_ALIAS,
    name: "Collaboration",
    element: () => import("./components/collaboration-header-app.element.js"),
    weight: 50,
  },
];
