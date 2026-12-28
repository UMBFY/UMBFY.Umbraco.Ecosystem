import { DISCUSSION_CREATE_MODAL_ALIAS } from "./services/discussion-create-modal.token.js";
import { NOTIFICATION_PREFERENCES_MODAL_ALIAS } from "./services/notification-preferences-modal.token.js";
import { CONFLICT_REVIEW_MODAL_ALIAS } from "./services/conflict-review-modal.token.js";
import { EDITORIAL_TASK_MODAL_ALIAS } from "./services/editorial-task-modal.token.js";
import { ASSIGNEE_PICKER_MODAL_ALIAS } from "./services/assignee-picker-modal.token.js";
import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";

export const HEADER_APP_ALIAS = "UMBFY.Collaboration.HeaderApp";
export const HEADER_APP_WEIGHT = 850;

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "blockAction", kind: "default",
    alias: "UMBFY.Collaboration.BlockDiscussionAction", name: "Block discussions",
    forBlockEditor: ["block-grid", "block-list"],
    api: () => import("./services/block-discussion-action.js"),
    meta: { label: "Block discussions / request change", icon: "icon-chat" },
  },
  { type: "modal", alias: NOTIFICATION_PREFERENCES_MODAL_ALIAS, name: "Notification preferences",
    element: () => import("./components/notification-preferences-modal.element.js") },
  // Optional Hub integration; the same sidebar is available from Inbox without Hub.
  {
    type: "umbfyPackageSettingsAction",
    alias: "UMBFY.Collaboration.NotificationPreferences.SettingsAction",
    name: "Personal notification preferences",
    meta: {
      packageId: "UMBFY.Umbraco.Collaboration",
      title: "Personal notification preferences",
      label: "Manage notification preferences",
      description: "Choose which notifications you receive. These preferences apply only to your account.",
      modalAlias: NOTIFICATION_PREFERENCES_MODAL_ALIAS,
    },
  } as unknown as UmbExtensionManifest,
  { type: "modal", alias: DISCUSSION_CREATE_MODAL_ALIAS, name: "New discussion",
    element: () => import("./components/discussion-create-modal.element.js") },
  { type: "modal", alias: CONFLICT_REVIEW_MODAL_ALIAS, name: "Review saved changes",
    element: () => import("./components/conflict-review-modal.element.js") },
  {
    type: "modal",
    alias: EDITORIAL_TASK_MODAL_ALIAS,
    name: "Editorial task",
    element: () => import("./components/editorial-task-form.element.js"),
  },
  {
    type: "modal",
    alias: ASSIGNEE_PICKER_MODAL_ALIAS,
    name: "Assignee picker",
    element: () => import("./components/assignee-picker-modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.Collaboration.PropertyDiscussionModal",
    name: "Field discussions",
    element: () => import("./components/property-discussion-modal.element.js"),
  },
  {
    type: "dashboard",
    alias: "UMBFY.Collaboration.Discussions.Catalog",
    name: "Collaboration dashboard",
    weight: 16,
    element: () => import("./components/discussion-catalog.element.js"),
    meta: { label: "Collaboration", pathname: "collaboration-discussions" },
    conditions: [{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }],
  },
  {
    type: "dashboard",
    alias: "UMBFY.Collaboration.Discussions.MediaCatalog",
    name: "Collaboration dashboard (Media)",
    weight: 16,
    element: () => import("./components/discussion-catalog.element.js"),
    meta: { label: "Collaboration", pathname: "collaboration-discussions" },
    conditions: [{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Media" }],
  },
  {
    type: "modal",
    alias: "UMBFY.Collaboration.DiscussionDetails",
    name: "Discussion details",
    element: () => import("./components/discussion-catalog-modal.element.js"),
  },
  {
    type: "workspaceView",
    alias: "UMBFY.Collaboration.Discussions.Document",
    name: "Collaboration Discussions (Content)",
    element: () => import("./components/discussions-workspace.element.js"),
    weight: 40,
    meta: { label: "Collaboration", pathname: "collaboration-discussions", icon: "icon-chat" },
    conditions: [{ alias: UMB_WORKSPACE_CONDITION_ALIAS, match: "Umb.Workspace.Document" }],
  },
  {
    type: "workspaceView",
    alias: "UMBFY.Collaboration.Discussions.Media",
    name: "Collaboration Discussions (Media)",
    element: () => import("./components/discussions-workspace.element.js"),
    weight: 40,
    meta: { label: "Collaboration", pathname: "collaboration-discussions", icon: "icon-chat" },
    conditions: [{ alias: "Umb.Condition.WorkspaceAlias", match: "Umb.Workspace.Media" }],
  },
  {
    type: "headerApp",
    alias: HEADER_APP_ALIAS,
    name: "UMBFY Collaboration",
    element: () => import("./components/collaboration-header-app.element.js"),
    weight: HEADER_APP_WEIGHT,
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
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.EditingWorkspaceContext.Document",
    name: "UMBFY Collaboration Document Editing Awareness",
    api: () => import("./services/collaboration-editing-context.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "document",
      },
    ],
  },
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.EditingWorkspaceContext.Media",
    name: "UMBFY Collaboration Media Editing Awareness",
    api: () => import("./services/collaboration-editing-context.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "media",
      },
    ],
  },
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.ConflictWorkspaceContext.Document",
    name: "UMBFY Collaboration Document Conflict Guard",
    api: () => import("./services/collaboration-conflict.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "document",
      },
    ],
  },
  {
    type: "workspaceContext",
    alias: "UMBFY.Collaboration.ConflictWorkspaceContext.Media",
    name: "UMBFY Collaboration Media Conflict Guard",
    api: () => import("./services/collaboration-conflict.service.js"),
    conditions: [
      {
        alias: "Umb.Condition.WorkspaceEntityType",
        match: "media",
      },
    ],
  },
];
