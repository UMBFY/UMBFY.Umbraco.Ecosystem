import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import {
  UMB_ENTITY_WORKSPACE_CONTEXT,
  UMB_NAMABLE_WORKSPACE_CONTEXT,
} from "@umbraco-cms/backoffice/workspace";
import { UMB_DOCUMENT_ENTITY_TYPE } from "@umbraco-cms/backoffice/document";
import { UMB_MEDIA_ENTITY_TYPE } from "@umbraco-cms/backoffice/media";
import { collaborationRealtimeClient } from "./collaboration-realtime.client.js";

export type CollaborationResourceTypeClaim = "content" | "media";

export interface CollaborationResourceClaim {
  resourceType: CollaborationResourceTypeClaim;
  resourceId: string;
}

/**
 * Maps Umbraco workspace entity context into Collaboration resource claims.
 * Isolated so routing/workspace details do not leak into UI components.
 */
export class CollaborationResourceContextService {
  static toClaim(
    entityType: string | undefined,
    unique: string | undefined | null,
  ): CollaborationResourceClaim | undefined {
    if (!entityType || !unique) {
      return undefined;
    }

    const id = String(unique).trim();
    if (!id) {
      return undefined;
    }

    if (entityType === UMB_DOCUMENT_ENTITY_TYPE) {
      return { resourceType: "content", resourceId: id };
    }

    if (entityType === UMB_MEDIA_ENTITY_TYPE) {
      return { resourceType: "media", resourceId: id };
    }

    return undefined;
  }
}

/**
 * Workspace-scoped tracker: observes official entity workspace context and
 * notifies the shared realtime client only when the supported resource changes.
 */
export class CollaborationResourceWorkspaceContext extends UmbControllerBase {
  #lastKey?: string;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (entity) => {
      if (!entity) {
        void this.#clear();
        return;
      }

      this.observe(entity.unique, (unique) => {
        const claim = CollaborationResourceContextService.toClaim(
          entity.getEntityType(),
          unique,
        );
        void this.#apply(claim);
      });
    });

    // Namable context is consumed so the controller stays attached while the
    // workspace is open; display names are resolved server-side.
    this.consumeContext(UMB_NAMABLE_WORKSPACE_CONTEXT, () => {
      /* no-op: server is authoritative for display names */
    });
  }

  override hostDisconnected(): void {
    void this.#clear();
    super.hostDisconnected();
  }

  async #apply(claim: CollaborationResourceClaim | undefined): Promise<void> {
    if (!claim) {
      await this.#clear();
      return;
    }

    const key = `${claim.resourceType}:${claim.resourceId}`;
    if (this.#lastKey === key) {
      return;
    }

    this.#lastKey = key;
    await collaborationRealtimeClient.setCurrentResource(claim);
  }

  async #clear(): Promise<void> {
    if (this.#lastKey === undefined) {
      return;
    }
    this.#lastKey = undefined;
    await collaborationRealtimeClient.clearCurrentResource();
  }
}

export { CollaborationResourceWorkspaceContext as api };
