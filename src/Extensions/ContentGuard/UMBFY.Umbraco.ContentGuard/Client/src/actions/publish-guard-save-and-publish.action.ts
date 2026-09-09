import {
  UMB_USER_PERMISSION_DOCUMENT_PUBLISH,
  UMB_USER_PERMISSION_DOCUMENT_UPDATE,
  UMB_DOCUMENT_PUBLISHING_WORKSPACE_CONTEXT,
  UMB_DOCUMENT_WORKSPACE_CONTEXT,
  UmbDocumentUserPermissionCondition,
} from "@umbraco-cms/backoffice/document";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbWorkspaceActionBase } from "@umbraco-cms/backoffice/workspace";
import type { UmbWorkspaceActionArgs } from "@umbraco-cms/backoffice/workspace";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMBFY_PUBLISH_GUARD_CONFIRM_MODAL } from "../modals/publish-guard-confirm-modal.token.js";
import {
  evaluatePublishGuard,
  publishGuardNeedsInterruption,
} from "../api/publish-guard.api.js";

/**
 * Save & Publish workspace action that evaluates Publish Guard before native saveAndPublish.
 */
export class ContentGuardPublishGuardSaveAndPublishWorkspaceAction extends UmbWorkspaceActionBase {
  constructor(host: UmbControllerHost, args: UmbWorkspaceActionArgs<never>) {
    super(host, args);
    this.setExecuting(false);
    this.disable();
    new UmbDocumentUserPermissionCondition(host, {
      host,
      config: {
        alias: "Umb.Condition.UserPermission.Document",
        allOf: [UMB_USER_PERMISSION_DOCUMENT_UPDATE, UMB_USER_PERMISSION_DOCUMENT_PUBLISH],
      },
      onChange: (permitted: boolean) => {
        if (permitted) {
          this.enable();
        } else {
          this.disable();
        }
      },
    });
  }

  override async execute(): Promise<void> {
    try {
      const documentWorkspace = await this.getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT);
      if (!documentWorkspace) {
        throw new Error("The document workspace context is missing");
      }

      const unique = documentWorkspace.getUnique();
      if (!unique) {
        throw new Error("Cannot publish without a document unique.");
      }

      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const bulk = await evaluatePublishGuard(async () => auth.getOpenApiConfiguration(), [
        { sourceKey: String(unique), cultures: null },
      ]);
      const evaluation = bulk.targets[0];

      if (evaluation && publishGuardNeedsInterruption(evaluation.decision)) {
        await umbOpenModal(this, UMBFY_PUBLISH_GUARD_CONFIRM_MODAL, {
          data: {
            unique: String(unique),
            cultures: null,
          },
        });
      }

      const publishingWorkspace = await this.getContext(UMB_DOCUMENT_PUBLISHING_WORKSPACE_CONTEXT);
      if (!publishingWorkspace) {
        throw new Error("The publishing workspace context is missing");
      }

      await publishingWorkspace.saveAndPublish({
        onActionStarting: () => this.setExecuting(true),
      });
    } finally {
      this.setExecuting(false);
    }
  }
}

export { ContentGuardPublishGuardSaveAndPublishWorkspaceAction as api };
