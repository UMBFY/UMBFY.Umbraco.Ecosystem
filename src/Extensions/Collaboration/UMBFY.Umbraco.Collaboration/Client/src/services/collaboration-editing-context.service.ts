import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import {
  collaborationRealtimeClient,
  type ResourceActivity,
  type ResourceCollaborator,
} from "./collaboration-realtime.client.js";

export type CollaborationEditingWorkspaceLike = {
  data?: {
    subscribe?: (
      cb: (value: unknown) => void,
    ) => { unsubscribe?: () => void } | (() => void);
  };
  persistedData?: {
    subscribe?: (
      cb: (value: unknown) => void,
    ) => { unsubscribe?: () => void } | (() => void);
  };
  getHasUnpersistedChanges?: () => boolean;
};

/**
 * Maps Umbraco workspace dirty state into Collaboration resource activity.
 * Isolated so Umbraco APIs do not leak into generic Collaboration state.
 */
export class CollaborationEditingContextService {
  /**
   * Viewing = open, no edit evidence.
   * UnsavedChanges = supported dirty flag.
   * Editing = previously dirty in this workspace session (e.g. after save).
   */
  static deriveActivity(options: {
    hasUnpersistedChanges: boolean;
    hadUnpersistedChanges: boolean;
  }): ResourceActivity {
    if (options.hasUnpersistedChanges) {
      return "UnsavedChanges";
    }
    if (options.hadUnpersistedChanges) {
      return "Editing";
    }
    return "Viewing";
  }

  static formatActivityLabel(activity: ResourceActivity): string {
    switch (activity) {
      case "UnsavedChanges":
        return "Unsaved changes";
      case "Editing":
        return "Editing";
      default:
        return "Viewing";
    }
  }

  static buildWarningMessage(
    collaborators: readonly ResourceCollaborator[],
    selfUserKey?: string,
  ): string | undefined {
    const others = collaborators.filter(
      (c) =>
        c.userKey !== selfUserKey &&
        (c.activity === "Editing" || c.activity === "UnsavedChanges"),
    );
    if (others.length === 0) {
      return undefined;
    }

    const strongest = others.reduce((best, current) => {
      const rank = (a: ResourceActivity) =>
        a === "UnsavedChanges" ? 3 : a === "Editing" ? 2 : 1;
      return rank(current.activity) > rank(best.activity) ? current : best;
    });

    if (strongest.activity === "UnsavedChanges" || strongest.hasUnsavedChanges) {
      return `${strongest.displayName} has unsaved changes on this page.`;
    }

    return `${strongest.displayName} is editing this page.`;
  }
}

/**
 * Workspace-scoped editing awareness: observes supported entity-detail dirty state
 * and emits only meaningful activity transitions (never per keypress).
 */
export class CollaborationEditingWorkspaceContext extends UmbControllerBase {
  #activity: ResourceActivity = "Viewing";
  #hadUnpersistedChanges = false;
  #warnedForResourceKey?: string;
  #dataUnsub?: () => void;
  #persistedUnsub?: () => void;
  #awarenessUnsub?: () => void;
  #notificationPeek?: (message: string) => void;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT, (workspace) => {
      this.#detachWorkspaceObservables();
      if (!workspace) {
        void this.#setActivity("Viewing");
        return;
      }

      this.#bindWorkspace(workspace as CollaborationEditingWorkspaceLike);
    });

    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      this.#notificationPeek = notifications
        ? (message: string) => {
            notifications.peek("warning", {
              data: {
                headline: "Collaboration",
                message,
              },
            });
          }
        : undefined;
    });

    this.#awarenessUnsub = collaborationRealtimeClient.onCurrentResourceAwarenessChange(
      (collaborators) => {
        this.#maybeWarn(collaborators);
      },
    );
  }

  override hostDisconnected(): void {
    this.#awarenessUnsub?.();
    this.#awarenessUnsub = undefined;
    this.#detachWorkspaceObservables();
    void this.#setActivity("Viewing");
    super.hostDisconnected();
  }

  #maybeWarn(collaborators: readonly ResourceCollaborator[]): void {
    const key = collaborationRealtimeClient.currentResourceKey;
    if (!key || this.#warnedForResourceKey === key || !this.#notificationPeek) {
      return;
    }

    const message = CollaborationEditingContextService.buildWarningMessage(collaborators);
    if (!message) {
      return;
    }

    this.#warnedForResourceKey = key;
    this.#notificationPeek(message);
  }

  #bindWorkspace(workspace: CollaborationEditingWorkspaceLike): void {
    const evaluate = () => {
      const dirty =
        typeof workspace.getHasUnpersistedChanges === "function"
          ? Boolean(workspace.getHasUnpersistedChanges())
          : false;

      if (dirty) {
        this.#hadUnpersistedChanges = true;
      }

      const next = CollaborationEditingContextService.deriveActivity({
        hasUnpersistedChanges: dirty,
        hadUnpersistedChanges: this.#hadUnpersistedChanges,
      });
      void this.#setActivity(next);
    };

    this.#dataUnsub = subscribeObservable(workspace.data, evaluate);
    this.#persistedUnsub = subscribeObservable(workspace.persistedData, evaluate);
    evaluate();
  }

  #detachWorkspaceObservables(): void {
    this.#dataUnsub?.();
    this.#persistedUnsub?.();
    this.#dataUnsub = undefined;
    this.#persistedUnsub = undefined;
    this.#hadUnpersistedChanges = false;
    this.#warnedForResourceKey = undefined;
  }

  async #setActivity(activity: ResourceActivity): Promise<void> {
    if (this.#activity === activity) {
      return;
    }
    const previous = this.#activity;
    this.#activity = activity;
    await collaborationRealtimeClient.setActivity(activity);

    // After a successful own save the workspace typically becomes clean.
    // Without reliable server session correlation, only this tab may advance baseline.
    if (
      previous === "UnsavedChanges" &&
      activity !== "UnsavedChanges" &&
      collaborationRealtimeClient.currentConflict
    ) {
      await collaborationRealtimeClient.refreshBaseline();
    }
  }
}

function subscribeObservable(
  observable:
    | {
        subscribe?: (
          cb: (value: unknown) => void,
        ) => { unsubscribe?: () => void } | (() => void);
      }
    | undefined,
  callback: () => void,
): (() => void) | undefined {
  if (!observable || typeof observable.subscribe !== "function") {
    return undefined;
  }

  const subscription = observable.subscribe(() => callback());
  if (typeof subscription === "function") {
    return subscription;
  }
  if (subscription && typeof subscription.unsubscribe === "function") {
    return () => subscription.unsubscribe?.();
  }
  return undefined;
}

export { CollaborationEditingWorkspaceContext as api };
