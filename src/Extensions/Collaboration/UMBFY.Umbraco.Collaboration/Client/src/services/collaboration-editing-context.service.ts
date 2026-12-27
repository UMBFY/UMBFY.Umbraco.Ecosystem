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
  isNew?: {
    subscribe?: (
      cb: (value: unknown) => void,
    ) => { unsubscribe?: () => void } | (() => void);
  };
  unique?: {
    subscribe?: (
      cb: (value: unknown) => void,
    ) => { unsubscribe?: () => void } | (() => void);
  };
  getHasUnpersistedChanges?: () => boolean;
  getData?: () => unknown;
  getPersistedData?: () => unknown;
  getUnique?: () => string | undefined | null;
};

/**
 * Deterministic dirty-tracking lifecycle for Collaboration editing awareness.
 * Separates workspace hydration from genuine user edits — no timeouts.
 */
export class CollaborationEditingDirtyTracker {
  #armed = false;
  #hadUnpersistedChanges = false;
  #resourceKey?: string;
  #isNew?: boolean;

  get armed(): boolean {
    return this.#armed;
  }

  get hadUnpersistedChanges(): boolean {
    return this.#hadUnpersistedChanges;
  }

  get resourceKey(): string | undefined {
    return this.#resourceKey;
  }

  /** Full reset for attach / navigation / detach. */
  reset(resourceKey?: string): void {
    this.#armed = false;
    this.#hadUnpersistedChanges = false;
    this.#resourceKey = resourceKey;
    this.#isNew = undefined;
  }

  /**
   * Evaluate workspace dirty state against arming rules.
   * Existing resources arm only after a clean persisted baseline.
   * Transient dirty during hydration never becomes UnsavedChanges.
   */
  evaluate(input: {
    resourceKey?: string;
    isNew?: boolean;
    hasData: boolean;
    hasPersistedData: boolean;
    hasUnpersistedChanges: boolean;
  }): ResourceActivity {
    if (input.resourceKey !== this.#resourceKey) {
      this.reset(input.resourceKey);
    }

    if (input.isNew !== undefined) {
      this.#isNew = input.isNew;
    }

    if (!this.#armed) {
      if (this.#isNew === false) {
        // Existing resource: wait for trustworthy clean persisted baseline.
        if (
          input.hasData &&
          input.hasPersistedData &&
          !input.hasUnpersistedChanges
        ) {
          this.#armed = true;
        }
        return "Viewing";
      }

      if (this.#isNew === true) {
        // Create scaffold: arm once current data exists (may already be dirty).
        if (!input.hasData) {
          return "Viewing";
        }
        this.#armed = true;
      } else {
        // isNew still unknown — stay unarmed through hydration.
        return "Viewing";
      }
    }

    if (input.hasUnpersistedChanges) {
      this.#hadUnpersistedChanges = true;
    }

    return CollaborationEditingContextService.deriveActivity({
      hasUnpersistedChanges: input.hasUnpersistedChanges,
      hadUnpersistedChanges: this.#hadUnpersistedChanges,
    });
  }
}

/**
 * Dirty-to-clean alone may be Undo, navigation, or discard. Advance the editing baseline
 * only when native persisted variant metadata actually changes in the same workspace.
 */
export class NativePersistenceTracker {
  #key?: string;
  #stamp?: string;
  #pending = false;

  reset(): void { this.#key = undefined; this.#stamp = undefined; this.#pending = false; }

  evaluate(key: string | undefined, persisted: unknown, armed: boolean, clean: boolean): boolean {
    if (key !== this.#key) { this.reset(); this.#key = key; }
    if (!key || !persisted || typeof persisted !== "object") return false;
    const data = persisted as { unique?: string; variants?: Array<{ culture?: string; segment?: string; updateDate?: string; publishDate?: string; state?: string }> };
    if (data.unique?.toLowerCase() !== key.toLowerCase() || !Array.isArray(data.variants) || !data.variants.length) return false;
    if (!data.variants.some(v => v.updateDate || v.publishDate)) return false;
    const stamp = JSON.stringify(data.variants.map(v => [v.culture ?? null, v.segment ?? null, v.updateDate ?? null, v.publishDate ?? null, v.state ?? null]));
    if (this.#stamp !== undefined && this.#stamp !== stamp && armed) this.#pending = true;
    this.#stamp = stamp;
    if (!armed || !clean || !this.#pending) return false;
    this.#pending = false;
    return true;
  }
}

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
  #tracker = new CollaborationEditingDirtyTracker();
  #persistence = new NativePersistenceTracker();
  #warnedForResourceKey?: string;
  #dataUnsub?: () => void;
  #persistedUnsub?: () => void;
  #isNewUnsub?: () => void;
  #uniqueUnsub?: () => void;
  #awarenessUnsub?: () => void;
  #notificationPeek?: (message: string) => void;
  #latestData?: unknown;
  #latestPersisted?: unknown;
  #latestIsNew?: boolean;
  #latestUnique?: string;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT, (workspace) => {
      this.#detachWorkspaceObservables();
      if (!workspace) {
        this.#tracker.reset();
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
    this.#tracker.reset();
    void this.#setActivity("Viewing");
    super.hostDisconnected();
  }

  #maybeWarn(collaborators: readonly ResourceCollaborator[]): void {
    const key = collaborationRealtimeClient.currentResourceKey;
    if (!key || this.#warnedForResourceKey === key || !this.#notificationPeek) {
      return;
    }

    const message = CollaborationEditingContextService.buildWarningMessage(
      collaborators,
      collaborationRealtimeClient.authenticatedUserKey,
    );
    if (!message) {
      return;
    }

    this.#warnedForResourceKey = key;
    this.#notificationPeek(message);
  }

  #bindWorkspace(workspace: CollaborationEditingWorkspaceLike): void {
    this.#latestData = undefined;
    this.#latestPersisted = undefined;
    this.#latestIsNew = undefined;
    this.#latestUnique = undefined;
    this.#tracker.reset();
    void this.#setActivity("Viewing");

    const evaluate = () => {
      const dirty =
        typeof workspace.getHasUnpersistedChanges === "function"
          ? Boolean(workspace.getHasUnpersistedChanges())
          : false;

      const hasData =
        this.#latestData !== undefined && this.#latestData !== null
          ? true
          : typeof workspace.getData === "function"
            ? workspace.getData() != null
            : false;

      const hasPersistedData =
        this.#latestPersisted !== undefined && this.#latestPersisted !== null
          ? true
          : typeof workspace.getPersistedData === "function"
            ? workspace.getPersistedData() != null
            : false;

      const unique =
        this.#latestUnique ??
        (typeof workspace.getUnique === "function"
          ? (workspace.getUnique() ?? undefined)
          : undefined);

      const resourceKey = unique ? String(unique) : undefined;

      const next = this.#tracker.evaluate({
        resourceKey,
        isNew: this.#latestIsNew,
        hasData,
        hasPersistedData,
        hasUnpersistedChanges: dirty,
      });
      void this.#setActivity(next);
      const persisted = typeof workspace.getPersistedData === "function" ? workspace.getPersistedData() : this.#latestPersisted;
      if (this.#persistence.evaluate(resourceKey, persisted, this.#tracker.armed, !dirty) &&
          resourceKey && collaborationRealtimeClient.currentResourceKey?.toLowerCase().endsWith(":" + resourceKey.toLowerCase())) {
        collaborationRealtimeClient.markOwnPersistGrace();
        void collaborationRealtimeClient.refreshBaseline();
      }
    };

    this.#dataUnsub = subscribeObservable(workspace.data, (value) => {
      this.#latestData = value;
      evaluate();
    });
    this.#persistedUnsub = subscribeObservable(workspace.persistedData, (value) => {
      this.#latestPersisted = value;
      evaluate();
    });
    this.#isNewUnsub = subscribeObservable(workspace.isNew, (value) => {
      this.#latestIsNew = typeof value === "boolean" ? value : undefined;
      evaluate();
    });
    this.#uniqueUnsub = subscribeObservable(workspace.unique, (value) => {
      const next =
        value === undefined || value === null ? undefined : String(value);
      if (next !== this.#latestUnique) {
        // Resource navigation within a reused workspace must not leak dirty state.
        this.#warnedForResourceKey = undefined;
        this.#latestData = undefined;
        this.#latestPersisted = undefined;
        // Keep last known isNew — workspace may not re-emit on sibling navigation.
        this.#tracker.reset(next);
        this.#persistence.reset();
        void this.#setActivity("Viewing");
      }
      this.#latestUnique = next;
      evaluate();
    });
    evaluate();
  }

  #detachWorkspaceObservables(): void {
    this.#dataUnsub?.();
    this.#persistedUnsub?.();
    this.#isNewUnsub?.();
    this.#uniqueUnsub?.();
    this.#dataUnsub = undefined;
    this.#persistedUnsub = undefined;
    this.#isNewUnsub = undefined;
    this.#uniqueUnsub = undefined;
    this.#latestData = undefined;
    this.#latestPersisted = undefined;
    this.#latestIsNew = undefined;
    this.#latestUnique = undefined;
    this.#tracker.reset();
    this.#persistence.reset();
    this.#warnedForResourceKey = undefined;
  }

  async #setActivity(activity: ResourceActivity): Promise<void> {
    if (this.#activity === activity) {
      return;
    }
    this.#activity = activity;
    await collaborationRealtimeClient.setActivity(activity);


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
  callback: (value: unknown) => void,
): (() => void) | undefined {
  if (!observable || typeof observable.subscribe !== "function") {
    return undefined;
  }

  const subscription = observable.subscribe((value) => callback(value));
  if (typeof subscription === "function") {
    return subscription;
  }
  if (subscription && typeof subscription.unsubscribe === "function") {
    return () => subscription.unsubscribe?.();
  }
  return undefined;
}

export { CollaborationEditingWorkspaceContext as api };
