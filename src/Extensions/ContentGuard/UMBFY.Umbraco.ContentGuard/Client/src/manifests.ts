import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";
import { UMB_DOCUMENT_ENTITY_TYPE } from "@umbraco-cms/backoffice/document";
import { UMB_MEDIA_ENTITY_TYPE } from "@umbraco-cms/backoffice/media";
import {
  UMB_ENTITY_IS_NOT_TRASHED_CONDITION_ALIAS,
} from "@umbraco-cms/backoffice/recycle-bin";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: "UMBFY.ContentGuard.Localization.En",
    name: "English (Content Guard)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  // The Hub reads this and shows Content Guard inside the UMBFY section (docs/architecture/adr/0005). Without such a
  // Hub nothing reads it, and the dashboard stays in Content.
  {
    type: "umbfyPackageNavigation",
    alias: "UMBFY.ContentGuard.Navigation",
    name: "Content Guard Navigation",
    weight: 70,
    meta: {
      label: "Content Guard",
      section: "Umb.Section.Content",
      pathname: "content-guard",
      items: [
        { label: "Content Health", icon: "icon-medical-emergency", path: "dashboard", dashboard: "UMBFY.ContentGuard.Dashboard" },
      ],
    },
  } as unknown as UmbExtensionManifest,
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
  {
    type: "workspaceView",
    alias: "UMBFY.ContentGuard.WorkspaceView.Document.WhereUsed",
    name: "Content Guard Where Used (Document)",
    element: () => import("./components/where-used.element.js"),
    weight: 50,
    meta: {
      label: "#contentGuard_whereUsed_title",
      pathname: "where-used",
      icon: "icon-link",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: "Umb.Workspace.Document",
      },
    ],
  },
  {
    type: "workspaceView",
    alias: "UMBFY.ContentGuard.WorkspaceView.Media.WhereUsed",
    name: "Content Guard Where Used (Media)",
    element: () => import("./components/where-used.element.js"),
    weight: 50,
    meta: {
      label: "#contentGuard_whereUsed_title",
      pathname: "where-used",
      icon: "icon-link",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: "Umb.Workspace.Media",
      },
    ],
  },
  {
    type: "workspaceView",
    alias: "UMBFY.ContentGuard.WorkspaceView.Document.Impact",
    name: "Content Guard Impact (Document)",
    element: () => import("./components/impact.element.js"),
    weight: 45,
    meta: {
      label: "#contentGuard_impact_title",
      pathname: "impact",
      icon: "icon-science",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: "Umb.Workspace.Document",
      },
    ],
  },
  {
    type: "workspaceView",
    alias: "UMBFY.ContentGuard.WorkspaceView.Media.Impact",
    name: "Content Guard Impact (Media)",
    element: () => import("./components/impact.element.js"),
    weight: 45,
    meta: {
      label: "#contentGuard_impact_title",
      pathname: "impact",
      icon: "icon-science",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: "Umb.Workspace.Media",
      },
    ],
  },
  {
    type: "modal",
    alias: "UMBFY.ContentGuard.Modal.SafeDeleteConfirm",
    name: "Content Guard Safe Delete Confirm Modal",
    element: () => import("./modals/safe-delete-confirm.modal.element.js"),
  },
  {
    type: "entityAction",
    kind: "trash",
    alias: "UMBFY.ContentGuard.EntityAction.Document.SafeDeleteTrash",
    name: "Content Guard Safe Delete Trash Document",
    api: () => import("./actions/safe-delete-trash.action.js"),
    weight: 1100,
    forEntityTypes: [UMB_DOCUMENT_ENTITY_TYPE],
    overwrites: "Umb.EntityAction.Document.RecycleBin.Trash",
    meta: {
      icon: "icon-trash",
      label: "#actions_trash",
      itemRepositoryAlias: "Umb.Repository.DocumentItem",
      recycleBinRepositoryAlias: "Umb.Repository.Document.RecycleBin",
    },
    conditions: [
      {
        alias: "Umb.Condition.UserPermission.Document",
        allOf: ["Umb.Document.Delete"],
      },
      {
        alias: UMB_ENTITY_IS_NOT_TRASHED_CONDITION_ALIAS,
      },
    ],
  },
  {
    type: "entityAction",
    kind: "trash",
    alias: "UMBFY.ContentGuard.EntityAction.Media.SafeDeleteTrash",
    name: "Content Guard Safe Delete Trash Media",
    api: () => import("./actions/safe-delete-trash.action.js"),
    weight: 1100,
    forEntityTypes: [UMB_MEDIA_ENTITY_TYPE],
    overwrites: "Umb.EntityAction.Media.RecycleBin.Trash",
    meta: {
      icon: "icon-trash",
      label: "#actions_trash",
      itemRepositoryAlias: "Umb.Repository.MediaItem",
      recycleBinRepositoryAlias: "Umb.Repository.Media.RecycleBin",
    },
    conditions: [
      {
        alias: UMB_ENTITY_IS_NOT_TRASHED_CONDITION_ALIAS,
      },
    ],
  },
  {
    type: "modal",
    alias: "UMBFY.ContentGuard.Modal.PublishGuardConfirm",
    name: "Content Guard Publish Guard Confirm Modal",
    element: () => import("./modals/publish-guard-confirm.modal.element.js"),
  },
  {
    type: "entityAction",
    kind: "contentPublish",
    alias: "UMBFY.ContentGuard.EntityAction.Document.PublishGuard",
    name: "Content Guard Publish Guard Document Publish",
    api: () => import("./actions/publish-guard-publish.action.js"),
    weight: 600,
    forEntityTypes: [UMB_DOCUMENT_ENTITY_TYPE],
    overwrites: "Umb.EntityAction.Document.Publish",
    meta: {
      icon: "icon-globe",
      label: "#actions_publish",
      additionalOptions: true,
      detailRepositoryAlias: "Umb.Repository.Document.Detail",
      publishingRepositoryAlias: "Umb.Repository.Document.Publishing",
    },
    conditions: [
      {
        alias: "Umb.Condition.UserPermission.Document",
        allOf: ["Umb.Document.Publish"],
      },
      {
        alias: UMB_ENTITY_IS_NOT_TRASHED_CONDITION_ALIAS,
      },
    ],
  },
  {
    type: "workspaceAction",
    kind: "default",
    alias: "UMBFY.ContentGuard.WorkspaceAction.Document.SaveAndPublish",
    name: "Content Guard Publish Guard Save And Publish",
    weight: 70,
    api: () => import("./actions/publish-guard-save-and-publish.action.js"),
    overwrites: "Umb.WorkspaceAction.Document.SaveAndPublish",
    meta: {
      label: "#buttons_saveAndPublish",
      look: "primary",
      color: "positive",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: "Umb.Workspace.Document",
      },
      {
        alias: UMB_ENTITY_IS_NOT_TRASHED_CONDITION_ALIAS,
      },
    ],
  },
];
